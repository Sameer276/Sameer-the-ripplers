using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class QueryPlanTests
{
    [TestMethod]
    public async Task Catalog_query_plans_are_measured_on_representative_disposable_data()
    {
        await using var f=await PostgresFixture.CreateAsync();await using var db=f.OpenDb();
        db.Products.AddRange(Enumerable.Range(1,5000).Select(i=>new Product{Title=i==1?"TEST ONLY RareNeedle":"TEST ONLY Garment "+i,Slug="test-only-plan-"+i,Status=PublicationStatus.Active,Variants=[new ProductVariant{Price=1000+i}]}));await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("ANALYZE ripplers.products; ANALYZE ripplers.product_variants");
        var latest=db.Products.AsNoTracking().Where(p=>p.Status==PublicationStatus.Active&&p.Variants.Any(v=>v.ArchivedAt==null)).OrderByDescending(p=>p.CreatedAt).ThenBy(p=>p.Id).Take(24).Select(p=>p.Id).ToQueryString();
        // EF prints its generated LIMIT parameter as a comment; bind that constant
        // explicitly in this fixed test query rather than recording parameter values.
        latest=System.Text.RegularExpressions.Regex.Replace(latest[(latest.IndexOf("SELECT",StringComparison.Ordinal))..],@"@[a-zA-Z0-9_]+","24");
        var reports=new List<object>();await using var connection=new NpgsqlConnection(f.ConnectionString);await connection.OpenAsync();
        foreach(var(name,sql) in new[]{("search","SELECT id FROM ripplers.products WHERE search_vector @@ websearch_to_tsquery('simple','RareNeedle')"),("latest",latest)})
        {
            await using var command=new NpgsqlCommand("EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) "+sql,connection);var raw=(string)(await command.ExecuteScalarAsync())!;using var parsed=JsonDocument.Parse(raw);var plan=parsed.RootElement[0];Assert.AreEqual(name=="search"?1.0:24.0,plan.GetProperty("Plan").GetProperty("Actual Rows").GetDouble());reports.Add(new{name,plan=plan.Clone()});
        }
        var directory=new DirectoryInfo(AppContext.BaseDirectory);while(directory is not null&&!File.Exists(Path.Combine(directory.FullName,"global.json")))directory=directory.Parent;
        await File.WriteAllTextAsync(Path.Combine(directory!.FullName,"docs","verification","phase-10-query-plans.json"),JsonSerializer.Serialize(new{testOnly=true,products=5000,analyzeBuffers=true,forcedPlannerOptions=false,reports},new JsonSerializerOptions{WriteIndented=true})+"\n");
    }
}
