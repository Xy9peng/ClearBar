using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClearBar
{
    // 仅在用户选择、粘贴或拖入时生成。名称用于本机列表，网络载荷使用固定序号。
    internal sealed class FeedbackFile
    {
        internal const int MaxCount=20,MaxBytes=16*1024*1024;
        const int MaxSource=24*1024*1024;
        internal string Name,Type;
        internal byte[] Bytes;
        internal BitmapSource Thumbnail;

        internal static bool Fits(IList<FeedbackFile> before,IList<FeedbackFile> added)
        {
            if(before.Count+added.Count>MaxCount) return false;
            int remaining=MaxBytes;
            foreach(var list in new[]{before,added})
                foreach(var file in list)
                    if(file==null || file.Bytes==null || file.Bytes.Length==0 || (remaining-=file.Bytes.Length)<0) return false;
            return true;
        }

        static void Dimensions(BitmapSource image)
        {
            if(image==null || image.PixelWidth<1 || image.PixelHeight<1 ||
                image.PixelWidth>16384 || image.PixelHeight>16384 || (long)image.PixelWidth*image.PixelHeight>24000000)
                throw new InvalidDataException();
        }

        static byte[] EncodeImage(BitmapSource image,bool jpeg)
        {
            BitmapEncoder encoder=jpeg?(BitmapEncoder)new JpegBitmapEncoder{QualityLevel=90}:new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image,null,null,null));
            using(var stream=new MemoryStream())
            {
                encoder.Save(stream);
                return stream.ToArray();
            }
        }

        internal static FeedbackFile Image(BitmapSource image,string name,bool jpeg=false)
        {
            Dimensions(image);
            // 只重编码像素，丢弃本机路径、EXIF、拍照位置及其他原文件元数据。
            var clean=new FormatConvertedBitmap(image,jpeg?PixelFormats.Bgr24:PixelFormats.Bgra32,null,0);
            var encoded=EncodeImage(clean,jpeg);
            if(encoded.Length>MaxBytes && !jpeg)
            {
                jpeg=true;
                encoded=EncodeImage(new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0),true);
            }
            if(encoded.Length>MaxBytes) throw new InvalidDataException();
            double scale=Math.Min(1,96.0/Math.Max(image.PixelWidth,image.PixelHeight));
            var preview=new TransformedBitmap(clean,new ScaleTransform(scale,scale));
            var thumb=BitmapFrame.Create(preview);
            var small=new WriteableBitmap(thumb);
            small.Freeze();
            return new FeedbackFile{Name=name,Type=jpeg?"jpg":"png",Bytes=encoded,Thumbnail=small};
        }

        internal static FeedbackFile ReadImage(Stream source,string name)
        {
            if(!source.CanSeek || source.Length<=0 || source.Length>MaxSource) throw new InvalidDataException();
            source.Position=0;
            var decoder=BitmapDecoder.Create(source,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand);
            if(!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder || decoder is BmpBitmapDecoder))
                throw new InvalidDataException();
            return Image(decoder.Frames[0],name,decoder is JpegBitmapDecoder);
        }

        internal static FeedbackFile Read(string path)
        {
            if(string.IsNullOrEmpty(path) || path.Length<4 || !char.IsLetter(path[0]) || path[1]!=':' ||
                path[2]!='\\' || path.IndexOf(':',2)>=0) throw new InvalidDataException();
            var drive=new DriveInfo(path.Substring(0,3)).DriveType;
            if(drive!=DriveType.Fixed && drive!=DriveType.Removable) throw new InvalidDataException();
            var file=new FileInfo(path);
            string ext=file.Extension.ToLowerInvariant();
            bool text=ext==".txt" || ext==".log";
            if(!text && !Motion.Local(path,true)) throw new InvalidDataException();
            if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0 ||
                file.Length<1 || file.Length>(text?MaxBytes:MaxSource)) throw new InvalidDataException();
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(!text) return ReadImage(input,file.Name);
                if(input.Length>MaxBytes) throw new InvalidDataException();
                using(var reader=new StreamReader(input,new UTF8Encoding(false,true),true))
                {
                    string content=reader.ReadToEnd();
                    if(content.Length==0 || content.IndexOf('\0')>=0) throw new InvalidDataException();
                    var bytes=Encoding.UTF8.GetBytes(content);
                    if(bytes.Length>MaxBytes) throw new InvalidDataException();
                    return new FeedbackFile{Name=file.Name,Type="txt",Bytes=bytes};
                }
            }
        }

        internal static bool CanRead(IDataObject data)
        {
            return data!=null && (data.GetDataPresent(DataFormats.FileDrop,false) ||
                data.GetDataPresent("PNG",false) || data.GetDataPresent(DataFormats.Bitmap,true) ||
                data.GetDataPresent(DataFormats.Dib,false));
        }

        // 某些截图工具只提供无文件头的 24/32 位 DIB。限制头、尺寸和行长后按像素导入。
        static FeedbackFile FromDib(byte[] bytes)
        {
            if(bytes.Length<40) throw new InvalidDataException();
            int header=BitConverter.ToInt32(bytes,0),width=BitConverter.ToInt32(bytes,4),height=BitConverter.ToInt32(bytes,8);
            int bits=BitConverter.ToUInt16(bytes,14);
            if((header!=40 && header!=108 && header!=124) || width<1 || width>16384 || height==0 ||
                height< -16384 || height>16384 || width*Math.Abs(height)>24000000 ||
                BitConverter.ToUInt16(bytes,12)!=1 || (bits!=24 && bits!=32) ||
                BitConverter.ToUInt32(bytes,16)!=0 || BitConverter.ToUInt32(bytes,32)!=0) throw new InvalidDataException();
            int stride=((width*bits+31)/32)*4,rows=Math.Abs(height);
            if(bytes.Length<header+stride*rows) throw new InvalidDataException();
            var pixels=new byte[stride*rows];
            for(int y=0;y<rows;y++)
                Buffer.BlockCopy(bytes,header+(height>0?rows-1-y:y)*stride,pixels,y*stride,stride);
            return Image(BitmapSource.Create(width,rows,96,96,bits==32?PixelFormats.Bgr32:PixelFormats.Bgr24,null,pixels,stride),"PNG");
        }

        static byte[] CopyData(IDataObject data,string type)
        {
            if(!data.GetDataPresent(type,false)) return null;
            var value=data.GetData(type,false);
            var bytes=value as byte[];
            if(bytes!=null && bytes.Length>0 && bytes.Length<=MaxSource) return (byte[])bytes.Clone();
            var stream=value as MemoryStream;
            return stream!=null && stream.Length>0 && stream.Length<=MaxSource?stream.ToArray():null;
        }

        // 在 UI 线程取出当前数据，工作线程不再访问剪贴板或拖放源。
        internal static Func<FeedbackFile[]> Prepare(IDataObject data,int available,int remaining=MaxBytes)
        {
            if(available<1 || remaining<1) throw new InvalidDataException();
            if(data.GetDataPresent(DataFormats.FileDrop,false))
            {
                var paths=data.GetData(DataFormats.FileDrop,false) as string[];
                if(paths==null || paths.Length==0 || paths.Length>available) throw new InvalidDataException();
                // 逐个读取，每个文件都扣除编码后的体积，不先把 20 个大图全部解码进内存。
                var copy=(string[])paths.Clone();
                return delegate
                {
                    int budget=remaining;
                    var result=new FeedbackFile[copy.Length];
                    for(int i=0;i<copy.Length;i++)
                    {
                        result[i]=Read(copy[i]);
                        if((budget-=result[i].Bytes.Length)<0)throw new InvalidDataException();
                    }
                    return result;
                };
            }
            var png=CopyData(data,"PNG");
            if(png!=null)
            {
                return delegate
                {
                    using(var input=new MemoryStream(png,false)) return new[]{ReadImage(input,"PNG")};
                };
            }
            var bitmap=data.GetData(DataFormats.Bitmap,true) as BitmapSource;
            if(bitmap==null)
            {
                var dib=CopyData(data,DataFormats.Dib);
                if(dib!=null) return ()=>new[]{FromDib(dib)};
            }
            Dimensions(bitmap);
            if(!bitmap.IsFrozen){bitmap=bitmap.Clone();bitmap.Freeze();}
            return ()=>new[]{Image(bitmap,"PNG")};
        }
    }
}
