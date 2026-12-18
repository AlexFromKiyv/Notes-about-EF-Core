using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data;

public class BloggingRepository : IBloggingRepository
{
    private readonly ApplicationDbContext _context;

    public BloggingRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> AddBlogAsync(Blog blog)
    {
        _context.Blogs.Add(blog);

        int count = await _context.SaveChangesAsync();

        return count == 1 ? true : false;
    }

    public IAsyncEnumerable<Blog> GetAllBlogsAsync()
        => _context.Blogs.AsAsyncEnumerable();

    public async Task<Blog?> GetBlogByNameAsync(string name)
        => await _context.Blogs.FirstOrDefaultAsync(b => b.Name == name);

    public Task<int> SaveChangesAsync()
    => _context.SaveChangesAsync();
}
