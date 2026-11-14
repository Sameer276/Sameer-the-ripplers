using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class RecoveryTests
{
    [TestMethod, TestCategory("DisasterRecovery")]
    public async Task Encrypted_backup_restores_only_into_empty_disposable_database()
    {
        await using var source=await PostgresFixture.CreateAsync();await using var schema=source.OpenDb();var expectedMigrations=schema.Database.GetMigrations().Count();var seed=await source.SeedInventoryAsync(10);
        await using(var scope=source.Factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<InventoryService>().ReserveAsync(Guid.NewGuid(),[new(seed.VariantId,seed.LocationId,2)],source.Clock.GetUtcNow().AddMinutes(10));
        var options=new NpgsqlConnectionStringBuilder(source.ConnectionString);var target="ripplers_restore_"+Guid.NewGuid().ToString("N");
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"global.json")))root=root.Parent;
        var directory=Path.Combine(root!.FullName,".local","phase10","recovery-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);Directory.CreateDirectory(Path.Combine(directory,"repository"));
        var passfile=Path.Combine(directory,"pgpass");var resticPass=Path.Combine(directory,"restic-password");
        static string Escape(string value)=>value.Replace("\\","\\\\").Replace(":","\\:");
        var host=options.Host is "localhost" or "127.0.0.1"?"host.docker.internal":options.Host;
        await File.WriteAllTextAsync(passfile,$"{host}:{options.Port}:*:{Escape(options.Username!)}:{Escape(options.Password!)}\n");
        await File.WriteAllTextAsync(resticPass,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        if(!OperatingSystem.IsWindows()){File.SetUnixFileMode(passfile,UnixFileMode.UserRead|UnixFileMode.UserWrite);File.SetUnixFileMode(resticPass,UnixFileMode.UserRead|UnixFileMode.UserWrite);}
        var adminOptions=new NpgsqlConnectionStringBuilder(source.ConnectionString){Database="postgres"};await using var admin=new NpgsqlConnection(adminOptions.ConnectionString);await admin.OpenAsync();
        var elapsed=Stopwatch.StartNew();var created=false;
        try
        {
            await using(var create=new NpgsqlCommand($"CREATE DATABASE \"{target}\"",admin)){await create.ExecuteNonQueryAsync();created=true;}
            async Task<int> Run(string action,string database)
            {
                var info=new ProcessStartInfo("docker"){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};
                foreach(var a in new[]{"run","--rm","--read-only","--tmpfs","/tmp:rw,noexec,nosuid,size=64m","--cap-drop=ALL","--security-opt=no-new-privileges:true"})info.ArgumentList.Add(a);
                if(!OperatingSystem.IsWindows())
                {
                    info.ArgumentList.Add("--add-host=host.docker.internal:host-gateway");
                    using var uid=Process.Start(new ProcessStartInfo("id","-u"){RedirectStandardOutput=true})!;var user=(await uid.StandardOutput.ReadToEndAsync()).Trim();await uid.WaitForExitAsync();info.ArgumentList.Add("--user="+user);
                }
                foreach(var mount in new[]{"repository:/repo","pgpass:/run/secrets/pgpass:ro","restic-password:/run/secrets/restic-password:ro"})
                {var parts=mount.Split(':',2);info.ArgumentList.Add("--volume");info.ArgumentList.Add(Path.Combine(directory,parts[0])+":"+parts[1]);}
                foreach(var entry in new[]{"PGHOST="+host,"PGPORT="+options.Port,"PGUSER="+options.Username,"PGDATABASE="+database,"PGPASS_SOURCE=/run/secrets/pgpass","RESTIC_REPOSITORY=/repo","RESTIC_PASSWORD_FILE=/run/secrets/restic-password"}){info.ArgumentList.Add("--env");info.ArgumentList.Add(entry);}
                info.ArgumentList.Add("ripplers-backup:phase10");info.ArgumentList.Add(action);
                using var process=Process.Start(info)!;var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();
                using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));try{await process.WaitForExitAsync(timeout.Token);}catch{process.Kill(true);throw;}
                var text=await output;var error=await errors;
                if(process.ExitCode!=0&&action!="restore-sandbox")Assert.Fail("Backup tool failed: "+error+text);
                return process.ExitCode;
            }
            Assert.AreEqual(0,await Run("init",options.Database!));Assert.AreEqual(0,await Run("backup",options.Database!));Assert.AreEqual(0,await Run("check",options.Database!));var backupSeconds=elapsed.Elapsed.TotalSeconds;elapsed.Restart();
            Assert.AreNotEqual(0,await Run("restore-sandbox","ripplers"),"Must refuse any real database name before connecting.");
            Assert.AreEqual(0,await Run("restore-sandbox",target));
            await using(var restored=new RipplersDbContext(new DbContextOptionsBuilder<RipplersDbContext>().UseNpgsql(new NpgsqlConnectionStringBuilder(options.ConnectionString){Database=target}.ConnectionString,p=>p.MigrationsHistoryTable("__EFMigrationsHistory","ripplers")).Options,source.Clock))
            {
                Assert.AreEqual(restored.Database.GetMigrations().Count(),(await restored.Database.GetAppliedMigrationsAsync()).Count());var stock=await restored.InventoryBalances.SingleAsync();Assert.AreEqual(10,stock.OnHand);Assert.AreEqual(2,stock.Reserved);Assert.AreEqual(1,await restored.InventoryReservations.CountAsync());Assert.AreEqual(1,await restored.InventoryMovements.CountAsync());Assert.AreEqual(0,await restored.Orders.CountAsync());
            }
            Assert.AreNotEqual(0,await Run("restore-sandbox",target),"Must refuse an existing nonempty recovery target.");
            await File.WriteAllTextAsync(Path.Combine(root.FullName,"docs","verification","phase-10-recovery.json"),JsonSerializer.Serialize(new{testOnly=true,tool="PostgreSQL 18 pg_dump/pg_restore and restic",encryptedAuthenticatedRepository=true,plaintextDumpOnDisk=false,backupAndIntegrityCheckSeconds=backupSeconds,restoreAndVerificationSeconds=elapsed.Elapsed.TotalSeconds,migrations=expectedMigrations,onHand=10,reserved=2,activeReservations=1,movements=1,realDatabaseOverwriteRefused=true,nonemptyTargetRefused=true,objectStorageFullDisasterRestoreVerified=false},new JsonSerializerOptions{WriteIndented=true})+"\n");
        }
        finally
        {
            if(created){if(!System.Text.RegularExpressions.Regex.IsMatch(target,"^ripplers_restore_[a-f0-9]{32}$"))throw new InvalidOperationException("Invalid recovery target.");await using var drop=new NpgsqlCommand($"DROP DATABASE \"{target}\" WITH (FORCE)",admin);await drop.ExecuteNonQueryAsync();}
            var resolved=Path.GetFullPath(directory);if(resolved.StartsWith(Path.GetFullPath(Path.Combine(root.FullName,".local","phase10"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            { foreach(var file in Directory.EnumerateFiles(resolved,"*",SearchOption.AllDirectories))File.SetAttributes(file,FileAttributes.Normal);Directory.Delete(resolved,true); }
        }
    }
}
