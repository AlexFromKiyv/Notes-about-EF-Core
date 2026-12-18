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

        var repository = new BloggingRepository(context);

        var controller = new BloggingControllerWithRepository(repository);

        var blog = await controller.GetBlog("Blog2");

        Assert.NotNull(blog);
        Assert.Equal("Blog2", blog.Name);
    }

    [Fact]

    public async Task GetAllBlogs()
    {
        using var context = Fixture.CreateContext();
        var repository = new BloggingRepository(context);
        var controller = new BloggingControllerWithRepository(repository);
        var blogs = await controller.GetAllBlogs().ToListAsync();
        Assert.Equal(2, blogs.Count);
    }

}
