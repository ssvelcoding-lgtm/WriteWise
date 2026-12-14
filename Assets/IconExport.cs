using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;

class IconExport {
    static void Main(){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        var frames=new List<byte[]>();
        using(var original=new Bitmap(@"Assets\WriteCraft-logo.png"))
        using(var source=new Bitmap(original.Width,original.Height,PixelFormat.Format32bppArgb)){
            using(var sourceGraphics=Graphics.FromImage(source))sourceGraphics.DrawImageUnscaled(original,0,0);
            // Only the exterior white margin is excluded by the icon mask.
            for(int y=0;y<source.Height;y++){
                for(int x=0;x<source.Width && source.GetPixel(x,y).R>120;x++)source.SetPixel(x,y,Color.Transparent);
                for(int x=source.Width-1;x>=0 && source.GetPixel(x,y).R>120;x--)source.SetPixel(x,y,Color.Transparent);
            }
            foreach(int size in sizes)using(var b=new Bitmap(size,size,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(b)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    g.DrawImage(source,new Rectangle(0,0,size,size),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
                }
                if(size==16||size==32||size==48||size==128||size==256)
                    b.Save(@"Browser\icon"+size+".png",ImageFormat.Png);
                using(var buffer=new MemoryStream()){
                    if(size==256)b.Save(buffer,ImageFormat.Png);
                    else{
                        var w=new BinaryWriter(buffer);
                        w.Write(40);w.Write(size);w.Write(size*2);w.Write((short)1);w.Write((short)32);
                        w.Write(0);w.Write(size*size*4);w.Write(new byte[16]);
                        for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++)w.Write(b.GetPixel(x,y).ToArgb());
                        for(int y=size-1;y>=0;y--){
                            var row=new byte[(size+31)/32*4];
                            for(int x=0;x<size;x++)if(b.GetPixel(x,y).A==0)row[x/8]|=(byte)(128>>(x%8));
                            w.Write(row);
                        }
                    }
                    frames.Add(buffer.ToArray());
                }
            }
        }
        using(var w=new BinaryWriter(File.Create(@"Assets\WriteCraft.ico"))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int start=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);
                w.Write((short)1);w.Write((short)32);w.Write(frames[i].Length);w.Write(start);start+=frames[i].Length;
            }
            foreach(var f in frames)w.Write(f);
        }
    }
}

