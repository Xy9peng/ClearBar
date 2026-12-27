using System;
using System.Collections.Generic;
using System.IO;

namespace ClearBar
{
    // 旧版偏好中的两个当前路径仍是唯一的选中项。附加区只记其他文件的位置，不复制媒体。
    internal sealed class MediaHistory
    {
        internal const int Limit=30;
        const int Start=31;
        const string Header="media-v1";
        readonly List<string> motion=new List<string>(),pictures=new List<string>();
        List<string> Items(bool picture){return picture?pictures:motion;}
        internal int Count(bool picture){return Items(picture).Count;}
        internal string[] Snapshot(bool picture){return Items(picture).ToArray();}

        internal void Remove(string path,bool picture)
        {
            Items(picture).RemoveAll(item=>string.Equals(item,path,StringComparison.OrdinalIgnoreCase));
        }

        internal bool Remember(string path,bool picture)
        {
            if(!Motion.SupportedPath(path,picture)) return false;
            var items=Items(picture);
            Remove(path,picture);
            items.Insert(0,path);
            if(items.Count>Limit) items.RemoveAt(Limit);
            return true;
        }

        // 启动时不探测磁盘，未接入的可移动盘也保留记录。
        internal void Read(string[] fields,string movie,string image)
        {
            motion.Clear();
            pictures.Clear();
            if(fields.Length>Start && fields[Start]==Header)
            {
                for(int i=Math.Min(fields.Length-1,Start+2*Limit);i>Start;i--)
                {
                    string line=fields[i];
                    if(string.IsNullOrEmpty(line) || line.Length<3 || line[1]!='|' || (line[0]!='P' && line[0]!='M')) continue;
                    Remember(line.Substring(2),line[0]=='P');
                }
            }
            Remember(movie,false);
            Remember(image,true);
        }

        internal string[] Append(string[] fields,string movie,string image)
        {
            var lines=new List<string>(fields);
            lines.Add(Header);
            foreach(string path in motion)
                if(!string.Equals(path,movie,StringComparison.OrdinalIgnoreCase)) lines.Add("M|"+path);
            foreach(string path in pictures)
                if(!string.Equals(path,image,StringComparison.OrdinalIgnoreCase)) lines.Add("P|"+path);
            return lines.ToArray();
        }

        internal enum State { Ready, Missing, Unavailable }

        // File.Exists 无法区分文件丢失、无权访问和磁盘离线。仅在就绪的本地盘确认失效时清理。
        internal static State Inspect(string path,bool picture,bool checkRead=false)
        {
            try
            {
                if(!Motion.Local(path,picture)) return State.Unavailable;
                var drive=new DriveInfo(path.Substring(0,3));
                if(!drive.IsReady) return State.Unavailable;
                try
                {
                    var attributes=File.GetAttributes(path);
                    if((attributes&FileAttributes.Directory)!=0) return State.Missing;
                    if((attributes&FileAttributes.Offline)!=0) return State.Unavailable;
                    // 路径检查只读元数据。切换前确认能读取，避免被独占的文件挤掉当前可用的方案。
                    if(checkRead)
                    {
                        using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                            if(!file.CanRead) return State.Unavailable;
                    }
                    return State.Ready;
                }
                catch(FileNotFoundException){return drive.IsReady?State.Missing:State.Unavailable;}
                catch(DirectoryNotFoundException){return drive.IsReady?State.Missing:State.Unavailable;}
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            catch(ArgumentException){}
            catch(NotSupportedException){}
            catch(System.Security.SecurityException){}
            return State.Unavailable;
        }
    }
}
