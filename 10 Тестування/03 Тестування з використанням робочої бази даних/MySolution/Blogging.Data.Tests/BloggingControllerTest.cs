namespace Blogging.Data.Tests;

public class BloggingControllerTest : IClassFixture<TestDatabaseFixture>
{
    public TestDatabaseFixture Fixture { get; }

    public BloggingControllerTest(TestDatabaseFixture fixture)
    {
        Fixture = fixture;
    }

    [Fact]
    public async Task GetBlogByName()
    {
        using var context = Fixture.CreateContext();

        var controller = new BloggingController(context);

        var blog = await controller.GetBlogByName("Blog2");

        Assert.NotNull(blog);
        Assert.Equal("Blog2", blog.Name);
    }

    [Fact]
    public async Task GetCountOfBlog()
    {
        using var context = Fixture.CreateContext();
        var controller = new BloggingController(context);
        var count = await controller.GetCount();
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task AddBlogUsingBloggingController()
    {
        using var context = Fixture.CreateContext();
        context.Database.BeginTransaction(); //!!!

        var controller = new BloggingController(context);
        var result = await controller.AddBlog("NewBlog", "http://newblog.com");

        context.ChangeTracker.Clear(); //!!!

        Blog? blog = await controller.GetBlogByName("NewBlog");
        int count = await controller.GetCount();

        Assert.Equal("http://newblog.com", blog.Url);
        Assert.Equal(3, count);
    }

}

