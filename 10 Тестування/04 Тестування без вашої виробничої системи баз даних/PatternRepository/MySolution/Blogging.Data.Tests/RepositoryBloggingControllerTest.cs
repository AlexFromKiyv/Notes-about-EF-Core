using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data.Tests;

public class RepositoryBloggingControllerTest
{
    [Fact]
    public async Task GetBlog()
    {
        // Arrange
        var repositoryMock = new Mock<IBloggingRepository>();
        repositoryMock
            .Setup(r => r.GetBlogByNameAsync("Blog2"))
            .Returns(Task.FromResult(new Blog { Name = "Blog2", Url = "http://blog2.com" }));

        var controller = new BloggingControllerWithRepository(repositoryMock.Object);

        // Act
        var blog = await controller.GetBlog("Blog2");

        // Assert
        repositoryMock.Verify(r => r.GetBlogByNameAsync("Blog2"));
        Assert.Equal("http://blog2.com", blog.Url);
    }
}

