using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data.Tests;

public class DatabaseConectionTest : IClassFixture<TestDatabaseFixture>
{
    public TestDatabaseFixture Fixture { get; }
    public DatabaseConectionTest(TestDatabaseFixture fixture)
    {
        Fixture = fixture;
    }

    [Fact]
    public void CanConnectToDatabase()
    {
        using var context = Fixture.CreateContext();
        // Check if the database can be connected
        Assert.True(context.Database.CanConnect());
    }
}
