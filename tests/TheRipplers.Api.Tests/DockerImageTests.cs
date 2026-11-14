using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TheRipplers.Api.Tests;

[TestClass, DoNotParallelize]
public sealed class DockerImageTests
{
    private static async Task<(int Code,string Text)> Docker(params string[] args)
    {
        var start=new ProcessStartInfo("docker"){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};foreach(var a in args)start.ArgumentList.Add(a);
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try{await process.WaitForExitAsync(timeout.Token);}catch{process.Kill(true);throw;}return(process.ExitCode,(await output)+(await error));
    }
    [TestMethod, TestCategory("Docker")]
    public async Task Application_images_run_as_nonroot_with_readonly_filesystems_and_no_published_ports()
    {
        var evidence=new List<object>();
        foreach(var service in new[]{"api","storefront","admin"})
        {
            var image="ripplers-"+service+":phase10";var inspect=await Docker("image","inspect",image);Assert.AreEqual(0,inspect.Code,inspect.Text);using var json=JsonDocument.Parse(inspect.Text);var config=json.RootElement[0].GetProperty("Config");var user=config.GetProperty("User").GetString();Assert.IsFalse(string.IsNullOrEmpty(user)||user is "0" or "root");
            var name="ripplers-smoke-"+Guid.NewGuid().ToString("N");
            try
            {
                var run=await Docker("run","-d","--name",name,"--network","none","--read-only","--tmpfs","/tmp:rw,nosuid,size=64m","--cap-drop=ALL","--security-opt=no-new-privileges:true","--add-host","api:127.0.0.1","-e","ASPNETCORE_ENVIRONMENT=Testing","-e","DataProtection__KeysPath=/tmp/keys",image);Assert.AreEqual(0,run.Code,run.Text);
                var healthy=false;for(var attempt=0;attempt<20;attempt++)
                {
                    var probe=service=="api"?await Docker("exec",name,"dotnet","TheRipplers.Api.dll","--health-probe"):service=="storefront"?await Docker("exec",name,"node","-e","fetch('http://127.0.0.1:4000/health/live').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"):await Docker("exec",name,"wget","-q","-O","/dev/null","http://127.0.0.1:8080/admin/");
                    if(probe.Code==0){healthy=true;break;}await Task.Delay(200);
                }
                if(!healthy){var log=await Docker("logs",name);Assert.Fail(service+" smoke failed: "+log.Text);}
                if(service=="api"){var media=await Docker("exec",name,"dotnet","TheRipplers.Api.dll","--media-probe");Assert.AreEqual(0,media.Code,media.Text);}
                evidence.Add(new{service,user,readOnly=true,network="none",publishedPorts=0,liveness=true,sizeBytes=json.RootElement[0].GetProperty("Size").GetInt64()});
            }
            finally{await Docker("rm","-f",name);}
        }
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"global.json")))root=root.Parent;
        await File.WriteAllTextAsync(Path.Combine(root!.FullName,"docs","verification","phase-10-images.json"),JsonSerializer.Serialize(new{testOnly=true,productionComposeDeployed=false,images=evidence},new JsonSerializerOptions{WriteIndented=true})+"\n");
    }
    [TestMethod, TestCategory("Docker")]
    public async Task Tls_gateway_configuration_validates_with_ephemeral_test_certificate()
    {
        var directory=Path.Combine(Path.GetTempPath(),"ripplers-tls-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try
        {
            using var key=RSA.Create(2048);var request=new CertificateRequest("CN=store.example.invalid",key,System.Security.Cryptography.HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);using var cert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddDays(1));
            await File.WriteAllTextAsync(Path.Combine(directory,"cert.pem"),cert.ExportCertificatePem());await File.WriteAllTextAsync(Path.Combine(directory,"key.pem"),key.ExportPkcs8PrivateKeyPem());
            var result=await Docker("run","--rm","--network","none","--read-only","--tmpfs","/tmp:rw,nosuid,size=32m","--tmpfs","/etc/nginx/conf.d:uid=101,gid=101,mode=0755","--add-host","api:127.0.0.1","--add-host","admin:127.0.0.1","--cap-drop=ALL","--security-opt=no-new-privileges:true","-e","PUBLIC_HOST=store.example.invalid","--volume",Path.Combine(directory,"cert.pem")+":/run/secrets/tls_cert:ro","--volume",Path.Combine(directory,"key.pem")+":/run/secrets/tls_key:ro","ripplers-gateway:phase10","nginx","-t");
            Assert.AreEqual(0,result.Code,result.Text);
        }
        finally{if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(directory),"^ripplers-tls-test-[a-f0-9]{32}$")&&Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))Directory.Delete(directory,true);}
    }
    [TestMethod, TestCategory("Docker")]
    public async Task Hardened_database_images_initialize_without_touching_development_volumes()
    {
        var directory=Path.Combine(Path.GetTempPath(),"ripplers-db-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));await File.WriteAllTextAsync(Path.Combine(directory,"password"),password);
        await File.WriteAllTextAsync(Path.Combine(directory,"redis.conf"),"bind 127.0.0.1\nprotected-mode yes\nrequirepass "+password+"\nsave \"\"\nappendonly no\n");
        try
        {
            foreach(var service in new[]{"postgres","redis"})
            {
                var name="ripplers-db-smoke-"+Guid.NewGuid().ToString("N");
                try
                {
                    var args=new List<string>{"run","-d","--name",name,"--network","none","--read-only","--tmpfs","/tmp:rw,nosuid,size=32m","--security-opt=no-new-privileges:true"};
                    if(service=="postgres")args.AddRange(["--tmpfs","/var/lib/postgresql:rw,nosuid,size=128m","--tmpfs","/var/run/postgresql:rw,nosuid,size=16m","--env","POSTGRES_USER=ripplers_smoke","--env","POSTGRES_DB=smoke","--env","POSTGRES_PASSWORD_FILE=/run/secrets/password","--volume",Path.Combine(directory,"password")+":/run/secrets/password:ro"]);
                    else args.AddRange(["--tmpfs","/data:rw,nosuid,size=16m","--volume",Path.Combine(directory,"redis.conf")+":/run/secrets/redis_config:ro"]);
                    args.Add("ripplers-"+service+":phase10");if(service=="redis")args.AddRange(["redis-server","/run/secrets/redis_config"]);
                    var run=await Docker(args.ToArray());Assert.AreEqual(0,run.Code,run.Text);var ready=false;
                    for(var i=0;i<40;i++)
                    {
                        var probe=service=="postgres"?await Docker("exec",name,"pg_isready","-U","ripplers_smoke","-d","smoke"):await Docker("exec",name,"sh","-c","export REDISCLI_AUTH=$(sed -n 's/^requirepass //p' /run/secrets/redis_config); redis-cli --no-auth-warning ping");
                        if(probe.Code==0&&(service=="postgres"||probe.Text.Trim()=="PONG")){ready=true;break;}await Task.Delay(200);
                    }
                    if(!ready){var log=await Docker("logs",name);Assert.Fail(service+" startup failed: "+log.Text);}
                    var user=await Docker("exec",name,"sh","-c","grep '^Uid:' /proc/1/status");Assert.AreEqual(0,user.Code,user.Text);Assert.AreNotEqual("0",System.Text.RegularExpressions.Regex.Matches(user.Text,"[0-9]+")[0].Value);
                    if(service=="redis"){var anonymous=await Docker("exec",name,"redis-cli","ping");StringAssert.Contains(anonymous.Text,"NOAUTH");}
                }
                finally{await Docker("rm","-f",name);}
            }
        }
        finally{if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(directory),"^ripplers-db-test-[a-f0-9]{32}$")&&Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))Directory.Delete(directory,true);}
    }
}
