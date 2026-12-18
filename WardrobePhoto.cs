using Godot;
using System;
using System.IO;
using static System.Buffers.Binary.BinaryPrimitives;

// Decode a bounded, local snapshot. Only pixels are passed on, never the source path or metadata.
internal static class WardrobePhoto
{
    private const int MaxBytes=24*1024*1024;

    public static Image Read(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,System.IO.FileAccess.Read,FileShare.Read);
        if(stream.Length is <24 or >MaxBytes) throw new InvalidDataException("请选择不超过 24 MB 的照片");
        var data=new byte[(int)stream.Length];
        stream.ReadExactly(data);
        return Decode(data);
    }

    private static void CheckSize(int width,int height)
    {
        if(width is <1 or >12000 || height is <1 or >12000 || (long)width*height>32_000_000)
            throw new InvalidDataException("照片尺寸不合适，请使用 3200 万像素以内的图片");
    }

    public static Image Decode(ReadOnlySpan<byte> data)
    {
        var image=new Image();
        try
        {
            if(data.Length is <24 or >MaxBytes) throw new InvalidDataException();
            int orientation=1;
            Error result;
            if(data[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) && data[12..16].SequenceEqual("IHDR"u8))
            {
                CheckSize(ReadInt32BigEndian(data[16..]),ReadInt32BigEndian(data[20..]));
                result=image.LoadPngFromBuffer(data);
            }
            else if(data[0]==255 && data[1]==216)
            {
                orientation=JpegHeader(data);
                result=image.LoadJpgFromBuffer(data);
            }
            else if(data.Length>=30 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
            {
                WebpHeader(data);
                result=image.LoadWebpFromBuffer(data);
            }
            else throw new InvalidDataException("请选择 JPG、PNG 或 WebP 图片");
            if(result!=Error.Ok || image.IsEmpty()) throw new InvalidDataException("照片无法读取，请换一张重试");
            CheckSize(image.GetWidth(),image.GetHeight());
            image.Convert(Image.Format.Rgba8);
            int side=Math.Max(image.GetWidth(),image.GetHeight());
            if(side>1800) image.Resize(Math.Max(1,image.GetWidth()*1800/side),Math.Max(1,image.GetHeight()*1800/side),Image.Interpolation.Bilinear);
            if(orientation is 2 or 3 or 7 or 5) image.FlipX();
            if(orientation is 3 or 4) image.FlipY();
            if(orientation is 6 or 7) image.Rotate90(ClockDirection.Clockwise);
            if(orientation is 5 or 8) image.Rotate90(ClockDirection.Counterclockwise);
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    private static void WebpHeader(ReadOnlySpan<byte> bytes)
    {
        for(int at=12;at<=bytes.Length-8;)
        {
            var tag=bytes.Slice(at,4);
            int length=ReadInt32LittleEndian(bytes[(at+4)..]);
            if(length<0 || length>bytes.Length-at-8) break;
            var chunk=bytes.Slice(at+8,length);
            if(tag.SequenceEqual("VP8X"u8) && length>=10)
            {
                if((chunk[0]&2)!=0) throw new InvalidDataException("请选择静态图片");
                CheckSize((ReadInt32LittleEndian(chunk[4..])&0xffffff)+1,(ReadInt32LittleEndian(chunk[6..])>>8)+1);
            }
            if(tag.SequenceEqual("VP8 "u8) && length>=10)
            {
                CheckSize(ReadUInt16LittleEndian(chunk[6..])&16383,ReadUInt16LittleEndian(chunk[8..])&16383);
                return;
            }
            if(tag.SequenceEqual("VP8L"u8) && length>=5)
            {
                int bits=ReadInt32LittleEndian(chunk[1..]);
                CheckSize((bits&16383)+1,((bits>>14)&16383)+1);
                return;
            }
            at+=8+length+(length&1);
        }
        throw new InvalidDataException("WebP 文件不完整");
    }

    private static int JpegHeader(ReadOnlySpan<byte> bytes)
    {
        int pos=2,orientation=1;
        while(pos<bytes.Length && bytes[pos]==255)
        {
            while(pos<bytes.Length && bytes[pos]==255) pos++;
            if(pos>bytes.Length-3) break;
            int marker=bytes[pos++];
            int length=ReadUInt16BigEndian(bytes[pos..]);
            if(length<2 || pos+length>bytes.Length) break;
            var body=bytes.Slice(pos+2,length-2);
            if(marker==225 && body.StartsWith("Exif\0\0"u8)) orientation=Orientation(body[6..]);
            if(marker is >=192 and <=195 && body.Length>=6)
            {
                CheckSize(ReadUInt16BigEndian(body[3..]),ReadUInt16BigEndian(body[1..]));
                return orientation;
            }
            pos+=length;
        }
        throw new InvalidDataException("JPG 文件不完整");
    }

    private static int Orientation(ReadOnlySpan<byte> exif)
    {
        if(exif.Length<10) return 1;
        bool le=exif.StartsWith("II"u8);
        int Short(ReadOnlySpan<byte> b)=>le?ReadUInt16LittleEndian(b):ReadUInt16BigEndian(b);
        int start=le?ReadInt32LittleEndian(exif[4..]):ReadInt32BigEndian(exif[4..]);
        if(start<8 || start>exif.Length-2) return 1;
        int count=Short(exif[start..]);
        for(int i=0;i<count;i++)
        {
            int pos=start+2+12*i;
            if(pos>exif.Length-12) break;
            if(Short(exif[pos..])==274 && Short(exif[(pos+2)..])==3)
                return Short(exif[(pos+8)..]);
        }
        return 1;
    }
}
