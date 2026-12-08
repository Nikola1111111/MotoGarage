using Microsoft.EntityFrameworkCore;
using MotoGarage.Data;
using Xunit;

namespace MotoGarage.Tests;

public class SqlServerModelTests
{
    [Fact]
    public void SchemaUsesSqlServerAndIncludesConstraintsAndSeedData()
    {
        using var db = new AppDb(new DbContextOptionsBuilder<AppDb>()
            .UseSqlServer("Server=localhost;Database=MotoGarageVerification;Integrated Security=true")
            .Options);
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [AspNetUsers]", sql);
        Assert.Contains("CREATE TABLE [Guides]", sql);
        Assert.Contains("decimal(10,2)", sql);
        Assert.Contains("CK_Guide_Cost", sql);
        Assert.Contains("CK_Review_Rating", sql);
        Assert.Contains("ON DELETE CASCADE", sql);
        Assert.Contains("Смяна на масло и филтър", sql);
    }
}
