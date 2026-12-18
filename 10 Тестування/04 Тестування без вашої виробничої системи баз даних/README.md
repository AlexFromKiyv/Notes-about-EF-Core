# Тестування без вашої виробничої системи баз даних

На цій сторінці ми розглядаємо методи написання автоматизованих тестів, які не залучають систему баз даних, що використовується застосунком у робочому середовищі; для цього база даних замінюється на тестовий дублер. Існують різні типи тестових дублерів і підходи до вирішення цього завдання; рекомендується детально ознайомитися з матеріалом «Вибір стратегії тестування», щоб повною мірою зрозуміти доступні варіанти. Нарешті, також можна проводити тестування з використанням вашої робочої бази даних; про це йдеться в розділі «Тестування з використанням робочої бази даних».


### Підготовка прикладу для патерн «Репозиторій»

```
md MySolution
cd MySolution
dotnet new sln
dotnet new classlib -o Blogging.Data
dotnet new xunit -o Blogging.Data.Tests
dotnet sln add ./Blogging.Data/Blogging.Data.csproj
dotnet sln add ./Blogging.Data.Tests/Blogging.Data.Tests.csproj
dotnet add ./Blogging.Data.Tests/Blogging.Data.Tests.csproj reference ./Blogging.Data/Blogging.Data.csproj
cd Blogging.Data
dotnet add package Microsoft.EntityFrameworkCore -v 9.0.19
```
Зверніть увагу шо не встановлюється пакет провайдера реальної системи БД.

Відкриемо рішення в VisualStudio.

Додамо класи в проект Blogging.Data.

```cs
public class Blog
{
    public int BlogId { get; set; }
    public string Name { get; set; }
    public string Url { get; set; }
}
```
```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }
}
```

## Патерн «Репозиторій»

Якщо ви вирішили писати тести без залучення робочої бази даних, рекомендованим підходом для цього є патерн «репозиторій» (repository pattern); Перший крок у впровадженні патерну «репозиторій» — це винесення запитів LINQ (для EF Core) в окремий шар, який згодом можна буде замінити заглушками або імітаційними об'єктами (моками). Ось приклад інтерфейсу репозиторію для нашої системи блогів:

```cs
namespace Blogging.Data;

public interface IBloggingRepository
{
    Task<Blog?> GetBlogByNameAsync(string name);

    IAsyncEnumerable<Blog> GetAllBlogsAsync();

    void AddBlog(Blog blog);

    Task<int> SaveChangesAsync();
}
```

A ось приклад реалізації для використання в робочому середовищі:

```cs
using Microsoft.EntityFrameworkCore;

namespace Blogging.Data;

public class BloggingRepository : IBloggingRepository
{
    private readonly ApplicationDbContext  _context;

    public BloggingRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public void AddBlog(Blog blog)
    {
        _context.Blogs.Add(blog);
    }

    public IAsyncEnumerable<Blog> GetAllBlogsAsync() 
        => _context.Blogs.AsAsyncEnumerable();

    public async Task<Blog?> GetBlogByNameAsync(string name)
        => await _context.Blogs.FirstOrDefaultAsync(b => b.Name == name);

    public Task<int> SaveChangesAsync()
    => _context.SaveChangesAsync();
}
```
Тут небагато чого: репозиторій просто обгортає контекст EF Core та надає методи, які виконують запити до бази даних та оновлюють його. Важливо зазначити, що наш метод GetAllBlogs повертає IAsyncEnumerable<Blog> (або IEnumerable<Blog>), а не IQueryable<Blog>. Повернення останнього означатиме, що оператори запитів все ще можна буде складати над результатом, що вимагатиме, щоб EF Core все ще брав участь у перетворенні запиту; це зруйнувало б сенс існування репозиторію. IAsyncEnumerable<Blog> дозволяє нам легко заглушати або імітувати те, що повертає репозиторій.

Для застосунку ASP.NET Core нам потрібно зареєструвати репозиторій як службу в механізмі впровадження залежностей (dependency injection), додавши наступне до методу ConfigureServices застосунку:

```cs
services.AddScoped<IBloggingRepository, BloggingRepository>();
```
Зрештою, наші контролери отримують служби репозиторію замість контексту EF Core та виконують на ній методи:

```cs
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
        _repository.AddBlog(new Blog { Name = name, Url = url });
        await _repository.SaveChangesAsync();
    }

}
```
На цьому етапі ваша програма побудована відповідно до шаблону репозиторію: єдина точка контакту з рівнем доступу до даних – EF Core – тепер здійснюється через рівень репозиторію, який виступає посередником між кодом програми та фактичними запитами до бази даних. Тепер тести можна створювати, просто замінюючи репозиторій заглушкою (stub) або використовуючи об’єкт-імітацію (mock) за допомогою вашої улюбленої бібліотеки для створення моків. Ось приклад тесту з використанням об’єкта-імітації та популярної бібліотеки Moq(треба додати до тестового проекту пакет Moq):

```
cd ..
cd Blogging.Data.Tests
dotnet add package Moq
```

```cs
using Moq;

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
```
Таким чином замінюєцья робота з БД.

Також якшо є можливість ми можемо виконати тестуванья з СУБД яка буде процювати в продакшин.

Момаемо пакет проавйдера БД.

```
dotnet add package Microsoft.EntityFrameworkCore.SqlServer -v 9.0.19
```

Додаемо клас фікстури.
```cs
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Blogging.Data.Tests;

public class TestDatabaseFixture
{
    private const string ConnectionString = @"Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0";

    private static readonly object _lock = new();
    private static bool _databaseInitialized;

    public TestDatabaseFixture()
    {
        lock (_lock)
        {
            if (!_databaseInitialized)
            {
                using (var context = CreateContext())
                {
                    context.Database.EnsureDeleted();
                    context.Database.EnsureCreated();

                    context.AddRange(
                        new Blog { Name = "Blog1", Url = "http://blog1.com" },
                        new Blog { Name = "Blog2", Url = "http://blog2.com" });
                    context.SaveChanges();
                }

                _databaseInitialized = true;
            }
        }
    }

    public ApplicationDbContext CreateContext()
        => new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(ConnectionString)
                .Options);
}
```
Робимо тест на підєднання.

```cs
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

```

Додаемо тест репозиторія і контроллера.

```cs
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
}
```
Тепер тестуеться і репозіторій і рівень вище контролер.


## SQLite в оперативній пам'яті

### Підготовка прикладу 

```
md MySolution
cd MySolution
dotnet new sln
dotnet new classlib -o Blogging.Data
dotnet new xunit -o Blogging.Data.Tests
dotnet sln add ./Blogging.Data/Blogging.Data.csproj
dotnet sln add ./Blogging.Data.Tests/Blogging.Data.Tests.csproj
dotnet add ./Blogging.Data.Tests/Blogging.Data.Tests.csproj reference ./Blogging.Data/Blogging.Data.csproj
cd Blogging.Data
dotnet add package Microsoft.EntityFrameworkCore -v 9.0.19
dotnet add package Microsoft.EntityFrameworkCore.Sqlite -v 9.0.19
```
Відкриемо рішення в VisualStudio.

Додамо класи в проект Blogging.Data.

```cs
public class Blog
{
    public int BlogId { get; set; }
    public string Name { get; set; }
    public string Url { get; set; }
}
```
```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }
}
```
```cs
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
}
```

## Тестування з використанням SQLite в оперативній пам'яті

SQLite можна легко налаштувати як провайдер EF Core для вашого набору тестів замість робочої системи баз даних (наприклад, SQL Server); детальнішу інформацію див. у документації до провайдера SQLite. Утім, під час тестування зазвичай доцільно використовувати функцію бази даних SQLite, що розміщується в оперативній пам’яті, оскільки це забезпечує легку ізоляцію тестів і позбавляє необхідності працювати з реальними файлами SQLite.

Щоб використовувати SQLite в оперативній пам'яті, важливо розуміти: щоразу, коли відкривається низькорівневе з'єднання, створюється нова база даних, а коли це з'єднання закривається — вона видаляється. У звичайних умовах DbContext в EF Core відкриває та закриває з’єднання з базою даних за потреби — щоразу під час виконання запиту, — щоб уникнути утримання з’єднання протягом невиправдано тривалого часу. Однак у випадку з SQLite, що працює в оперативній пам’яті, це призводило б до скидання бази даних щоразу; тому, як обхідний шлях, ми відкриваємо з’єднання перед передачею його в EF Core і забезпечуємо його закриття лише після завершення тесту:

```cs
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
}
```
Тепер тести можуть викликати CreateContext, який повертає контекст, що використовує з’єднання, налаштоване нами в конструкторі; це гарантує наявність чистої бази даних із попередньо завантаженими даними.

```cs

public class SqliteInMemoryBloggingControllerTest : IDisposable
{

    //...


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
```
Ці тести перевіряють наступний контроллер.

```cs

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
```

## Заміна провайдера, зареєстрованого в системі впровадження залежностей (dependency injection).

Під час тестування коду, який визначає контекст з впровадження залежностей, реєстрація служби застосунку зазвичай налаштовує контекст на використання робочої системи баз даних. Оскільки налаштування другого провайдера для того самого контексту не призводить до видалення першого, перед реєстрацією контексту в SQLite необхідно видалити наявну реєстрацію. Починаючи з EF Core 11, це можна зробити за допомогою RemoveDbContext:

```cs
var services = new ServiceCollection();

// Register the application's services, including BloggingContext configured to use SQL Server
new Startup(new ConfigurationBuilder().Build()).ConfigureServices(services);

// Replace the SQL Server registration with one that uses SQLite in-memory
services.RemoveDbContext<BloggingContext>();
services.AddDbContext<BloggingContext>(b => b.UseSqlite(_connection));
```
Детальнішу інформацію про видалення реєстрації контексту в системі впровадження залежностей перед заміною його постачальника див. у розділі «Видалення реєстрації DbContext».