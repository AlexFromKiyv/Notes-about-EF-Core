using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data;

public class BloggingController
{
    public ApplicationDbContext context { get; }

    public BloggingController(ApplicationDbContext context)
    {
        this.context = context;
    }

    public async Task<Blog?> GetBlogByName(string name)
    {
        return await context.Blogs.FirstOrDefaultAsync(b => b.Name == name);
    }

    public IAsyncEnumerable<Blog> GetAllBlogs()
        => context.Blogs.OrderBy(b => b.Name).AsAsyncEnumerable();

    public async Task<int> AddBlog(string name, string url)
    {
        var blog = new Blog { Name = name, Url = url };
        context.Blogs.Add(blog);
        return await context.SaveChangesAsync();
    }

    public async Task<int> UpdateBlogUrlByName(string name, string newUrl)
    {
        // Note: it isn't usually necessary to start a transaction for updating. This is done here for illustration purposes only.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);


        var blog = await context.Blogs.FirstOrDefaultAsync(b => b.Name == name);
        if (blog == null)
        {
            return 0;
        }

        blog.Url = newUrl;
        int count = await context.SaveChangesAsync();

        await transaction.CommitAsync();

        return count;
    }

}