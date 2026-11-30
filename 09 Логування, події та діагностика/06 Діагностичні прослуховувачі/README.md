# Діагностичні прослуховувачі

Діагностичні прослуховувачі дозволяють прослуховувати будь-яку подію EF Core, яка відбувається в поточному процесі .NET. Клас DiagnosticListener є частиною загального механізму в .NET для отримання діагностичної інформації із запущених програм.

Діагностичні прослуховувачі не підходять для отримання подій з одного екземпляра DbContext. Перехоплювачі EF Core надають доступ до тих самих подій з реєстрацією для кожного контексту.

Діагностичні прослуховувачі не призначені для ведення журналу. Спробуйте використовувати просте ведення журналу або Microsoft.Extensions.Logging для ведення журналу.

## Підготовка до прикладу

Types.cs

```cs
public class Blog
{
    public int Id { get; set; }
    public string Name { get; set; }

    public ICollection<Post> Posts { get; } = new List<Post>();
}

public class Post
{
    public int Id { get; set; }
    public string Title { get; set; }

    public Blog Blog { get; set; }
}
```
Helpers.cs
```cs
partial class Program
{
    private static async Task CreateDatabase()
    {
        using var context = new ApplicationDbContextFactory().CreateDbContext(null);
        
        Console.WriteLine("Deleting and re-creating database MyDB...");
        await context.Database.EnsureDeletedAsync();
        await context.Database.EnsureCreatedAsync();
        Console.WriteLine("Done. Database MyDB is clean and fresh.");
    }

    public static async Task PopulateDatabase()
    {
        using var context = new ApplicationDbContextFactory().CreateDbContext(null);
        context.Add(
            new Blog
            {
                Name = "EF Blog",
                Posts =
                {
                    new Post { Title = "EF Core 3.1!" },
                    new Post { Title = "EF Core 5.0!" }
                }
            });
    await context.SaveChangesAsync();
    }
}
```
```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.LogTo(Console.WriteLine, LogLevel.Information)
            .EnableSensitiveDataLogging();
    }

}

public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[]? args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        string connectionString = @"Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0";
        
        optionsBuilder.UseSqlServer(connectionString);

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
```

```cs

static async Task DoAsync(Func<Task> doIt)
{
    await CreateDatabase();
    await PopulateDatabase();

    await doIt();
}
await DoAsync(ChangeBlog);

async Task ChangeBlog()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    var blog = await context.Blogs.Include(e => e.Posts).SingleAsync();

    blog.Name = "EF Core Blog";
    context.Remove(blog.Posts.First());
    blog.Posts.Add(new Post { Title = "EF Core 6.0!" });

    await context.SaveChangesAsync();

}
```


## Приклад: Спостереження за діагностичними подіями

Обробка подій EF Core — це двоетапний процес. Спершу необхідно створити спостерігача для самого DiagnosticListener:

```cs
public class DiagnosticObserver : IObserver<DiagnosticListener>
{
    public void OnCompleted()
        => throw new NotImplementedException();

    public void OnError(Exception error)
        => throw new NotImplementedException();

    public void OnNext(DiagnosticListener value)
    {
        if (value.Name == DbLoggerCategory.Name) // "Microsoft.EntityFrameworkCore"
        {
            value.Subscribe(new KeyValueObserver());
        }
    }
}
```
Метод OnNext шукає DiagnosticListener, що надходить від EF Core. Цей слухач має назву «Microsoft.EntityFrameworkCore», яку можна отримати з класу DbLoggerCategory, як показано в прикладі.

Після цього такий спостерігач має бути зареєстрований на глобальному рівні — наприклад, у методі Main програми або в файлі Program.cs:

```cs
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

DiagnosticListener.AllListeners.Subscribe(new DiagnosticObserver());

```
По-друге, щойно об’єкт DiagnosticListener для EF Core знайдено, створюється новий спостерігач (observer), який працює за принципом «ключ-значення» і підписується на безпосередні події EF Core. Наприклад:

```cs
public class KeyValueObserver : IObserver<KeyValuePair<string, object>>
{
    public void OnCompleted()
        => throw new NotImplementedException();

    public void OnError(Exception error)
        => throw new NotImplementedException();

    public void OnNext(KeyValuePair<string, object> value)
    {
        if (value.Key == CoreEventId.ContextInitialized.Name)
        {
            var payload = (ContextInitializedEventData)value.Value;
            Console.WriteLine($"EF is initializing {payload.Context.GetType().Name} ");
        }

        if (value.Key == RelationalEventId.ConnectionOpening.Name)
        {
            var payload = (ConnectionEventData)value.Value;
            Console.WriteLine($"EF is opening a connection to {payload.Connection.ConnectionString} ");
        }
    }
}
```
Цього разу метод OnNext викликається з парою «ключ/значення» для кожної події EF Core. Ключем є назва події, яку можна отримати з одного з таких джерел:

* CoreEventId для подій, спільних для всіх постачальників баз даних EF Core
* RelationalEventId для подій, спільних для всіх постачальників реляційних баз даних
* Аналогічний клас для подій, характерних для поточного постачальника бази даних. Наприклад, SqlServerEventId для постачальника SQL Server.

Value пари «ключ/значення» — це тип корисного навантаження, специфічний для конкретної події. Тип очікуваного корисного навантаження зазначено в описі кожної події, визначеної в цих класах подій.

Наприклад, наведений вище код обробляє події ContextInitialized та ConnectionOpening. У першому випадку корисним навантаженням є ContextInitializedEventData, а в другому — ConnectionEventData.

    Порада

    ToString перевизначається в кожному класі даних події EF Core для створення еквівалентного повідомлення журналу для події. Наприклад, виклик ContextInitializedEventData.ToString генерує повідомлення "Entity Framework Core 5.0.0 initialized 'BlogsContext' using provider 'Microsoft.EntityFrameworkCore.Sqlite' with options: None".

Приклад містить просту консольну програму, яка вносить зміни до бази даних блогу та виводить виявлені діагностичні події.

```cs
DiagnosticListener.AllListeners.Subscribe(new DiagnosticObserver());
static async Task DoAsync(Func<Task> doIt)
{
    await CreateDatabase();
    await PopulateDatabase();

    await doIt();
}
await DoAsync(ChangeBlog);

async Task ChangeBlog()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    var blog = await context.Blogs.Include(e => e.Posts).SingleAsync();

    blog.Name = "EF Core Blog";
    context.Remove(blog.Posts.First());
    blog.Posts.Add(new Post { Title = "EF Core 6.0!" });

    await context.SaveChangesAsync();
}
```

Вимкнемо логування.


```cs
    //protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    //{
    //    optionsBuilder.LogTo(Console.WriteLine, LogLevel.Information)
    //        .EnableSensitiveDataLogging();
    //}
```

В результаті отримаємо 

```
Deleting and re-creating database MyDB...
EF is initializing ApplicationDbContext
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
EF is opening a connection to Data Source=(localdb)\mssqllocaldb;Initial Catalog=master;Integrated Security=True;Connect Retry Count=0
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
EF is opening a connection to Data Source=(localdb)\mssqllocaldb;Initial Catalog=master;Integrated Security=True;Connect Retry Count=0
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
Done. Database MyDB is clean and fresh.
EF is initializing ApplicationDbContext
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
EF is initializing ApplicationDbContext
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
EF is opening a connection to Server=(localdb)\mssqllocaldb;Database=MyDB;Trusted_Connection=True;ConnectRetryCount=0
```