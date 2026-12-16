using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data.Tests;

[Collection("TransactionalTests")]
public class TransactionalBloggingControllerTest : IDisposable
{
    public TransactionalBloggingControllerTest(TransactionalTestDatabaseFixture fixture)
    => Fixture = fixture;

    public TransactionalTestDatabaseFixture Fixture { get; }

    public void Dispose()
    {
        Fixture.Cleanup();
    }

    [Fact]
    public async Task UpdateBlogUrl()
    {
        using (var context = Fixture.CreateContext())
        {
            var controller = new BloggingController(context);
            await controller.UpdateBlogUrlByName("Blog2", "http://blog2_updated.com");
        }

        using (var context = Fixture.CreateContext())
        {
            var blog = await context.Blogs.SingleAsync(b => b.Name == "Blog2");
            Assert.Equal("http://blog2_updated.com", blog.Url);
        }
    }

}
