using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace AsterDesk {
    internal sealed partial class Shell {
        string[] privateClipboard=new string[0];bool privateClipboardCut;
        void ClearPrivateClipboard(){privateClipboard=new string[0];privateClipboardCut=false;}
        static bool SameOrBelow(string path,string parent){
            string p=Path.GetFullPath(path).TrimEnd('\\'),r=Path.GetFullPath(parent).TrimEnd('\\');
            return p.Equals(r,StringComparison.OrdinalIgnoreCase)||p.StartsWith(r+"\\",StringComparison.OrdinalIgnoreCase);
        }
        static void CopyTree(string source,string target,string scope){
            Store.RequireInside(scope,target);
            var attr=File.GetAttributes(source);
            if((attr&FileAttributes.ReparsePoint)!=0)throw new IOException("Links and reparse points are not imported or copied.");
            if((attr&FileAttributes.Directory)==0){File.Copy(source,target,false);return;}
            Directory.CreateDirectory(target);
            foreach(string child in Directory.EnumerateFileSystemEntries(source))CopyTree(child,Path.Combine(target,Path.GetFileName(child)),scope);
        }
        static void TransferItem(string source,string destination,string scope,bool move,bool internalSource){
            source=Path.GetFullPath(source).TrimEnd('\\');
            Store.RequireInside(scope,destination);
            if(internalSource)Store.RequireInside(scope,source);
            if(move&&!internalSource)throw new IOException("External imports are always copies.");
            if(!File.Exists(source)&&!Directory.Exists(source))throw new IOException("Source no longer exists.");
            if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("Links are not supported.");
            string leaf=Path.GetFileName(source);
            if(!ValidLeaf(leaf))throw new IOException("The source name is not valid.");
            string target=Path.Combine(destination,leaf);
            Store.RequireInside(scope,target);
            if(source.Equals(target,StringComparison.OrdinalIgnoreCase)){
                if(move)throw new IOException("Already in this folder.");
                bool folder=Directory.Exists(source);string stem=folder?leaf:Path.GetFileNameWithoutExtension(leaf),ext=folder?"":Path.GetExtension(leaf);
                int i=1;do{target=Path.Combine(destination,stem+" - copy"+(i==1?"":" ("+i+")")+ext);i++;}while(File.Exists(target)||Directory.Exists(target));
                Store.RequireInside(scope,target);
            }
            if(Directory.Exists(source)&&SameOrBelow(destination,source))throw new IOException("Cannot place a folder inside itself.");
            if(File.Exists(target)||Directory.Exists(target))throw new IOException("An item with that name already exists.");
            if(move){if(Directory.Exists(source))Directory.Move(source,target);else File.Move(source,target);return;}
            string temp=Path.Combine(destination,".aster-transfer-"+Guid.NewGuid().ToString("N"));
            try{CopyTree(source,temp,scope);if(Directory.Exists(temp))Directory.Move(temp,target);else File.Move(temp,target);}
            finally{
                // Only the unique staging copy created by this operation, never the source.
                if(File.Exists(temp))File.Delete(temp);
                else if(Directory.Exists(temp))Directory.Delete(temp,true);
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct FileHandleInfo {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
            public uint VolumeSerial, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle,out FileHandleInfo info);
        static void OverwriteFourPasses(string scope,string path,Action<int> report){
            Store.RequireInside(scope,path);
            if(!File.Exists(path))throw new IOException("File no longer exists.");
            var attrs=File.GetAttributes(path);
            if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Compressed|FileAttributes.SparseFile|FileAttributes.Encrypted|FileAttributes.ReadOnly))!=0)
                throw new IOException("This file has unsupported attributes for overwrite deletion. It was not deleted.");
            // A Windows filesystem overwrite is only best-effort, especially for SSDs,
            // VHDX, copy-on-write layers, snapshots, file metadata and alternate streams.
            byte[] buffer=new byte[1024*1024];
            using(var rng=RandomNumberGenerator.Create())
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Write,FileShare.None,buffer.Length,FileOptions.WriteThrough)){
                FileHandleInfo info;
                if(!GetFileInformationByHandle(stream.SafeFileHandle,out info)||info.Links!=1||((FileAttributes)info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Compressed|FileAttributes.SparseFile|FileAttributes.Encrypted|FileAttributes.ReadOnly))!=0)throw new IOException("File identity or hard-link count could not be verified. It was not deleted.");
                long length=stream.Length;
                for(int pass=1;pass<=4;pass++){
                    if(report!=null)report(pass);
                    stream.Position=0;long remaining=length;
                    while(remaining>0){rng.GetBytes(buffer);int n=(int)Math.Min(buffer.Length,remaining);stream.Write(buffer,0,n);remaining-=n;}
                    stream.Flush(true);
                }
            }
            Store.RequireInside(scope,path);
            File.Delete(path);
        }
    }
}
