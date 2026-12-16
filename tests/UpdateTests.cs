using Checkpoint;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

static class UpdateTests
{
    public static async Task Run(bool live){
        var data="sample release"u8.ToArray();
        string hash=Convert.ToHexString(SHA256.HashData(data));
        var names=new[]{"Plyfinch-Setup.exe","Plyfinch-win-x64.zip"};
        var json=JsonSerializer.Serialize(new{tag_name="v0.17.0",draft=false,prerelease=false,body="notes",
            assets=names.Select(name=>new{name,digest="sha256:"+hash,size=data.Length})});
        foreach(var installed in new[]{true,false}){
            var asset=AppRelease.Parse(json,installed);
            if(asset.Asset!=names[installed?0:1] || asset.Version<=new Version(0,16,0))throw new Exception("Release selection");
            await asset.VerifyCopy(new MemoryStream(data),Stream.Null,_=>{},default);
            foreach(var bad in new[]{data[..^1],data.Concat(new byte[]{0}).ToArray(),new byte[data.Length]}){
                try{await asset.VerifyCopy(new MemoryStream(bad),Stream.Null,_=>{},default);throw new Exception("Bad asset accepted");}
                catch(InvalidDataException){}
            }
            if(live){
                var published=await AppRelease.Latest(installed);
                if(published.Version!=AppRelease.Current)throw new Exception("Release mismatch");
                var path=await published.Download(_=>{});
                if(!File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine("dist",published.Asset))))
                    throw new Exception("Public download differs");
                File.Delete(path);
                Directory.Delete(Path.GetDirectoryName(path)!);
                Console.WriteLine($"PASS anonymous download {published.Version} {published.Asset} {published.Size} bytes");
            }
        }
        foreach(var bad in new[]{json.Replace("v0.17.0","v0.17.0-preview"),json.Replace("false","true"),json.Replace(hash,"123")}){
            try{AppRelease.Parse(bad,true);throw new Exception("Invalid release accepted");}catch(InvalidDataException){}
        }
        Console.WriteLine("PASS channel, version, package choice, truncation, oversize and SHA-256 checks");
    }
}
