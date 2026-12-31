using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;

namespace AsterDesk {
    internal sealed partial class Shell {
        const int MaxArchiveEntries=50000;
        static void ArchiveAdd(ZipArchive zip,string scope,string path,string entryName,ref int count,int depth){
            if(depth>100||++count>MaxArchiveEntries)throw new IOException("Archive exceeds the supported file or folder limit.");
            Store.RequireInside(scope,path);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Cannot archive a reparse point.");
            if(Directory.Exists(path)){
                zip.CreateEntry(entryName+"/");
                foreach(string child in Directory.EnumerateFileSystemEntries(path)){
                    string leaf=Path.GetFileName(child);if(!ValidLeaf(leaf))throw new IOException("Unsupported filename: "+leaf);
                    ArchiveAdd(zip,scope,child,entryName+"/"+leaf,ref count,depth+1);
                }
            }else{
                using(var source=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var output=zip.CreateEntry(entryName,CompressionLevel.Optimal).Open())source.CopyTo(output);
            }
        }
        static void CreateZip(string scope,string[] sources,string target){
            Store.RequireInside(scope,target);
            if(File.Exists(target)||Directory.Exists(target))throw new IOException("The ZIP name already exists.");
            string temp=Path.Combine(Path.GetDirectoryName(target),".aster-zip-"+Guid.NewGuid().ToString("N"));
            bool created=false;
            try{
                foreach(string path in sources){
                    Store.RequireInside(scope,path);
                    if(Directory.Exists(path)&&target.StartsWith(path.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Select a destination outside the folder being compressed.");
                    // Destination is a sibling of the selected items in the Explorer.
                }
                using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                    created=true;
                    using(var zip=new ZipArchive(fs,ZipArchiveMode.Create,true)){
                        int count=0;foreach(string path in sources.Distinct(StringComparer.OrdinalIgnoreCase)){
                            string leaf=Path.GetFileName(path);if(!ValidLeaf(leaf))throw new IOException("Unsupported filename.");
                            ArchiveAdd(zip,scope,path,leaf,ref count,0);
                        }
                    }
                    fs.Flush(true);
                }
                File.Move(temp,target);created=false;
            }finally{if(created)try{File.Delete(temp);}catch{}}
        }
        static void ExtractZip(string scope,string source,string target){
            Store.RequireInside(scope,source);Store.RequireInside(scope,target);
            if(File.Exists(target)||Directory.Exists(target))throw new IOException("The destination already exists. Choose a new folder name.");
            string stage=Path.Combine(Path.GetDirectoryName(target),".aster-unzip-"+Guid.NewGuid().ToString("N"));
            bool created=false;
            try{
                using(var fs=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var zip=new ZipArchive(fs,ZipArchiveMode.Read)){
                    if(zip.Entries.Count>MaxArchiveEntries)throw new IOException("This ZIP contains too many entries.");
                    long free=new DriveInfo(Path.GetPathRoot(target)).AvailableFreeSpace;
                    long budget=Math.Max(0,free-64L*1024*1024);long total=0;
                    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    // Validate every path and declared size before writing any extracted content.
                    foreach(var entry in zip.Entries){
                        string name=entry.FullName.Replace('\\','/');
                        string leafPath=name.EndsWith("/")?name.Substring(0,name.Length-1):name;
                        string[] pieces=leafPath.Split('/');
                        if(pieces.Length>100||pieces.Any(p=>!ValidLeaf(p))||String.IsNullOrEmpty(leafPath))throw new IOException("Unsafe or unsupported ZIP path: "+name);
                        if(!seen.Add(leafPath))throw new IOException("Duplicate ZIP path: "+name);
                        string dest=Path.Combine(stage,String.Join(@"\",pieces));Store.RequireInside(stage,dest);Store.RequireInside(scope,dest);
                        if(entry.Length<0||entry.Length>budget-total)throw new IOException("Not enough free vault space to extract this ZIP.");
                        total+=entry.Length;
                    }
                    if(Directory.Exists(stage)||File.Exists(stage))throw new IOException("Extraction staging folder already exists.");
                    Directory.CreateDirectory(stage);created=true;long actual=0;var buf=new byte[65536];
                    foreach(var entry in zip.Entries){
                        string name=entry.FullName.Replace('\\','/');bool directory=name.EndsWith("/");
                        string dest=Path.Combine(stage,name.TrimEnd('/').Replace('/','\\'));Store.RequireInside(stage,dest);Store.RequireInside(scope,dest);
                        if(directory){Directory.CreateDirectory(dest);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using(var input=entry.Open())
                        using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            long written=0;int read;
                            while((read=input.Read(buf,0,buf.Length))>0){
                                if(read>entry.Length-written||read>budget-actual)throw new IOException("ZIP expanded beyond its declared size or storage limit.");
                                output.Write(buf,0,read);written+=read;actual+=read;
                            }
                            if(written!=entry.Length)throw new IOException("ZIP entry size was inconsistent.");
                            output.Flush(true);
                        }
                    }
                }
                Directory.Move(stage,target);created=false;
            }finally{if(created)try{DeleteArchiveStage(scope,stage);}catch{}}
        }
        static void DeleteArchiveStage(string scope,string path){
            Store.RequireInside(scope,path);
            foreach(var file in Directory.EnumerateFiles(path)){Store.RequireInside(scope,file);File.Delete(file);}
            foreach(var dir in Directory.EnumerateDirectories(path))DeleteArchiveStage(scope,dir);
            Directory.Delete(path,false);
        }
    }
}
