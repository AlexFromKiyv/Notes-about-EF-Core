using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data;

public interface IBloggingRepository
{
    Task<Blog?> GetBlogByNameAsync(string name);

    IAsyncEnumerable<Blog> GetAllBlogsAsync();

    Task<bool> AddBlogAsync(Blog blog);

    Task<int> SaveChangesAsync();
}
