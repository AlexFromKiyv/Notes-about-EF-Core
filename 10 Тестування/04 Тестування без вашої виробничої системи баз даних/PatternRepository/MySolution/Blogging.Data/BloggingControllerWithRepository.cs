using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data;

public class BloggingControllerWithRepository
{
    private readonly IBloggingRepository _repository;
    public BloggingControllerWithRepository(IBloggingRepository repository)
    {
        _repository = repository;
    }
    public async Task<Blog?> GetBlog(string name)
    => await _repository.GetBlogByNameAsync(name);

    public IAsyncEnumerable<Blog> GetAllBlogs()
        => _repository.GetAllBlogsAsync();

    public async Task AddBlog(string name, string url)
    {
        await _repository.AddBlogAsync(new Blog { Name = name, Url = url });
    }

}
