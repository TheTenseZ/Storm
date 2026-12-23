using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class InviteCover {
    const int Size=80;
    // Only the small, re-encoded image is shared. Never send local paths or source metadata.
    public static byte[]? Create(string folder,string? key){
        if(key is not {Length:36}||key[32..] is not (".jpg" or ".png")||!Guid.TryParseExact(key[..32],"N",out _))return null;
        try{
            using var image=Image.FromFile(Path.Combine(folder,"covers",key));
            int side=Math.Min(image.Width,image.Height);
            using var tile=new Bitmap(Size,Size);
            using(var g=Graphics.FromImage(tile)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(image,new Rectangle(0,0,Size,Size),(image.Width-side)/2,(image.Height-side)/2,side,side,GraphicsUnit.Pixel);
            }
            using var stream=new MemoryStream();
            tile.Save(stream,ImageFormat.Jpeg);
            var bytes=stream.ToArray();
            return Valid(bytes)?bytes:null;
        }catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException){return null;}
    }

    // Inspect JPEG segment lengths and dimensions without decoding network images on the host.
    public static bool Valid(byte[]? bytes){
        if(bytes is not {Length:>=32 and <=6144}||bytes[0]!=255||bytes[1]!=216||bytes[^2]!=255||bytes[^1]!=217)return false;
        for(int i=2;i+9<bytes.Length;){
            if(bytes[i]!=255)return false;
            int marker=bytes[i+1],length=bytes[i+2]*256+bytes[i+3];
            if(length<2||i+2+length>bytes.Length)return false;
            if(marker==0xc0)return length>=11&&bytes[i+4]==8&&bytes[i+5]==0&&bytes[i+6]==Size&&bytes[i+7]==0&&bytes[i+8]==Size;
            if(marker is not (0xe0 or 0xdb or 0xc4))return false;
            i+=length+2;
        }
        return false;
    }
}
