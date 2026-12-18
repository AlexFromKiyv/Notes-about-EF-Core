using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data.Tests;

public class SqliteInMemoryBloggingControllerTest : IDisposable
{
    private readonly DbConnection _connection;
    private readonly DbContextOptions<ApplicationDbContext> _contextOptions;

    public SqliteInMemoryBloggingControllerTest()
    {
        // Create and open a connection. This creates the SQLite in-memory database, which will persist until the connection is closed
        // at the end of the test (see Dispose below).
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        // These options will be used by the context instances in this test suite, including the connection opened above.
        _contextOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        // Create the schema and seed some data
        using var context = new ApplicationDbContext(_contextOptions);
        context.Database.EnsureCreated();

        context.AddRange(
            new Blog { Name = "Blog1", Url = "http://blog1.com" },
            new Blog { Name = "Blog2", Url = "http://blog2.com" });
        context.SaveChanges();
    }

    ApplicationDbContext CreateContext() => new ApplicationDbContext(_contextOptions);

    public void Dispose() => _connection.Dispose();


    [Fact]
    public async Task GetBlogByName()
    {
        using var context = CreateContext();
        var controller = new BloggingController(context);

        var blog = await controller.GetBlogByName("Blog2");

        Assert.Equal("http://blog2.com", blog?.Url);
    }

    [Fact]
    public async Task GetAllBlogs()
    {
        using var context = CreateContext();
        var controller = new BloggingController(context);

        var blogs = new List<Blog>();
        await foreach (var blog in controller.GetAllBlogs())
        {
            blogs.Add(blog);
        }

        Assert.Collection(
            blogs,
            b => Assert.Equal("Blog1", b.Name),
            b => Assert.Equal("Blog2", b.Name));
    }

    [Fact]
    public async Task AddBlog()
    {
        using var context = CreateContext();
        var controller = new BloggingController(context);

        await controller.AddBlog("Blog3", "http://blog3.com");

        var blog = await context.Blogs.SingleAsync(b => b.Name == "Blog3");
        Assert.Equal("http://blog3.com", blog.Url);
    }

    [Fact]
    public async Task UpdateBlogUrl()
    {
        using var context = CreateContext();
        var controller = new BloggingController(context);

        await controller.UpdateBlogUrlByName("Blog2", "http://blog2_updated.com");

        var blog = await context.Blogs.SingleAsync(b => b.Name == "Blog2");
        Assert.Equal("http://blog2_updated.com", blog.Url);
    }
}
