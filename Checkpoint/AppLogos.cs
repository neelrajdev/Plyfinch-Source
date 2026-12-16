using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Checkpoint;

public partial class MainWindow
{
    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory {
        [PreserveSig] int GetImage(System.Drawing.Size size,uint flags,out nint bitmap);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string name,nint context,ref Guid id,out IShellItemImageFactory factory);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint handle);

    readonly Dictionary<string,ImageSource> pickerLogos=new(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim iconWork=new(2);
    static BitmapSource? ReadLogo(AppChoice app){
        if(app.AppId==null && SHGetFileInfo(app.Path,0,out var info,(uint)Marshal.SizeOf<FileInfoNative>(),0x100)!=0 && info.Icon!=0){
            try{
                var icon=Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                icon.Freeze();
                return icon;
            }finally{DestroyIcon(info.Icon);}
        }
        string path=app.AppId==null?app.Path:@"shell:AppsFolder\"+app.AppId;
        Guid id=typeof(IShellItemImageFactory).GUID;
        if(SHCreateItemFromParsingName(path,0,ref id,out var factory)<0)return null;
        try{
            // SIIGBF_ICONONLY avoids opening document preview providers.
            if(factory.GetImage(new(32,32),4,out var bitmap)<0 || bitmap==0)return null;
            try{
                var source=Imaging.CreateBitmapSourceFromHBitmap(bitmap,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }finally{DeleteObject(bitmap);}
        }finally{Marshal.ReleaseComObject(factory);}
    }
    FrameworkElement PickerLogo(AppChoice app){
        var holder=new Border{Width=23,Height=23,Child=Symbols.Draw("monitor",17,Muted)};
        void Use(ImageSource source){
            var image=new Image{Source=source};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            holder.Child=image;
        }
        if(pickerLogos.TryGetValue(app.Identity,out var cached))Use(cached);
        else holder.Loaded+=async (_,_)=>{
            await iconWork.WaitAsync();
            try{
                if(!holder.IsLoaded)return;
                if(!pickerLogos.TryGetValue(app.Identity,out var source)){
                    source=await Task.Run(()=>ReadLogo(app));
                    if(source==null)return;
                    if(pickerLogos.Count>=64)pickerLogos.Remove(pickerLogos.Keys.First());
                    pickerLogos[app.Identity]=source;
                }
                if(holder.IsLoaded)Use(source);
            }catch(Exception e) when(e is COMException or ArgumentException or InvalidOperationException or System.IO.IOException or NotSupportedException){
                // Keep the generic app icon when a shell provider cannot supply artwork.
            }finally{iconWork.Release();}
        };
        return holder;
    }
}
