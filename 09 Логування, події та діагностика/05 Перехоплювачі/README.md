# Перехоплювачі

Перехоплювачі Entity Framework Core (EF Core) дозволяють перехоплювати, змінювати та/або придушувати операції EF Core. Це включає низькорівневі операції з базою даних, такі як виконання команди, а також операції вищого рівня, такі як виклики SaveChanges.

Перехоплювачі відрізняються від логування та діагностики тим, що вони дозволяють змінювати або придушувати перехоплювану операцію.

Перехоплювачі реєструються для кожного екземпляра DbContext під час налаштування контексту. Використовуйте діагностичний слухач, щоб отримати ту саму інформацію, але для всіх екземплярів DbContext у процесі.


## Доступні перехоплювачі

У наступній таблиці наведено доступні інтерфейси перехоплювачів:

|Інтерфейс перехоплювача|Перехоплені операції|Singleton|
|-----------------------|--------------------|---------|
|IDbCommandInterceptor | Створення команд. Виконання команд. Помилки команд. Видалення DbDataReader команди |Ні|
|IDbConnectionInterceptor|Відкриття та закриття з’єднань. Створення з’єднань. Збої з’єднання|Ні|
|IDbTransactionInterceptor|Створення транзакцій. Використання існуючих транзакцій.Фіксація транзакцій. Відкат транзакцій. Створення та використання точок збереження
Невдалі транзакції.|Ні|
|ISaveChangesInterceptor|SavingChanges/SavedChanges. SaveChangesFailed/SaveChangesCanceled. Оптимістичне керування паралельністю.|Ні|
|IMaterializationInterceptor|Створення, ініціалізація та фіналізація екземплярів сутностей з результатів запиту|Так|
|IQueryExpressionInterceptor|Зміна дерева виразів LINQ перед компіляцією запиту|Так|
|IIdentityResolutionInterceptor|Вирішення конфліктів ідентифікації під час відстеження об'єктів|Так|

## Реєстрація перехоплювачів

Перехоплювачі реєструються за допомогою AddInterceptors під час налаштування екземпляра DbContext. Зазвичай це робиться шляхом перевизначення DbContext.OnConfiguring. Наприклад:

```cs
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .LogTo(Console.WriteLine,LogLevel.Information)
        .AddInterceptors(new TaggedQueryCommandInterceptor());
```

Або ж, AddInterceptors можна викликати як частину AddDbContext або під час створення екземпляра DbContextOptions для передачі конструктору DbContext.

    Порада

    OnConfiguring все ще викликається, коли використовується AddDbContext або екземпляр DbContextOptions передається конструктору DbContext. Це робить його ідеальним місцем для застосування конфігурації контексту незалежно від того, як побудовано DbContext.

Перехоплювачі часто не мають стану, що означає, що один екземпляр перехоплювача може бути використаний для всіх екземплярів DbContext. Наприклад:

```cs
public class TaggedQueryCommandInterceptorContext : BlogsContext
{
    private static readonly TaggedQueryCommandInterceptor _interceptor
        = new TaggedQueryCommandInterceptor();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(_interceptor);
}
```

Кожен екземпляр перехоплювача повинен реалізовувати один або декілька інтерфейсів, похідних від IInterceptor. Кожен екземпляр слід реєструвати лише один раз, навіть якщо він реалізує кілька інтерфейсів перехоплення; EF Core маршрутизуватиме події для кожного інтерфейсу відповідно до потреб.

## Перехоплювачі-синглетони

Деякі перехоплювачі реалізують ISingletonInterceptor (див. таблицю вище); ці перехоплювачі зареєстровані як сервіси-синглетони у внутрішньому постачальнику послуг EF Core, тобто один екземпляр спільно використовується всіма екземплярами DbContext, які використовують того самого постачальника послуг.

Оскільки синглетони перехоплювачі стають частиною внутрішньої конфігурації служби EF Core, кожен окремий екземпляр перехоплювача призводить до створення нового внутрішнього постачальника служби. Передача нового екземпляра перехоплювача-синглтона щоразу, коли налаштовується DbContext, наприклад, у AddDbContext, зрештою призведе до виникнення ManyServiceProvidersCreatedWarning та зниження продуктивності.

    Попередження

    Завжди повторно використовуйте один і той самий екземпляр перехоплювача-синглтона для всіх екземплярів DbContext. Не створюйте новий екземпляр щоразу, коли налаштовується контекст.

Наприклад, наступне є неправильним, оскільки для кожної конфігурації контексту створюється новий екземпляр перехоплювача:

```cs
// Don't do this! A new instance each time causes a new internal service provider to be built.
services.AddDbContext<CustomerContext>(
    b => b.UseSqlServer(connectionString)
          .AddInterceptors(new MyMaterializationInterceptor()));
```

Натомість, повторно використовуйте той самий екземпляр:

```cs
// Correct: reuse a single interceptor instance
var interceptor = new MyMaterializationInterceptor();
services.AddDbContext<CustomerContext>(
    b => b.UseSqlServer(connectionString)
          .AddInterceptors(interceptor));
```
Або використовуйте статичне поле:

```cs
public class CustomerContext : DbContext
{
    private static readonly MyMaterializationInterceptor _interceptor = new();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(_interceptor);
}
```

Оскільки ці перехоплювачі є синглетон об'єктами, вони повинні бути потокобезпечними. Зазвичай вони не повинні мати змінний стан. Якщо вам потрібно отримати доступ до обмежених сервісів (таких як поточний DbContext), використовуйте Context або подібні властивості для даних події, що передаються кожному методу перехоплювача.

## Перехоплення бази даних

    Примітка

    Перехоплення бази даних доступне лише для постачальників реляційних баз даних.

Низькорівневе перехоплення бази даних розділене на три інтерфейси, показані в наступній таблиці.

|Перехоплювач|Перехоплені операції з базою даних|
|------------|----------------------------------|
|IDbCommandInterceptor|Створення команд. Виконання команд. Помилки команд. Видалення DbDataReader команди.|
|IDbConnectionInterceptor|Відкриття та закриття з’єднань. Створення з’єднань. Збої з’єднання.|
|IDbTransactionInterceptor|Створення транзакцій. Використання існуючих транзакцій. Фіксація транзакцій.Відкат транзакцій. Створення та використання точок збереження. Невдалі транзакції.|

Базові класи DbCommandInterceptor, DbConnectionInterceptor та DbTransactionInterceptor містять реалізації без операцій для кожного методу у відповідному інтерфейсі. Використовуйте базові класи, щоб уникнути необхідності реалізовувати невикористовувані методи перехоплення.

Методи кожного типу перехоплювача йдуть парами, причому перший викликається перед початком операції з базою даних, а другий — після її завершення. Наприклад, DbCommandInterceptor.ReaderExecuting викликається перед виконанням запиту, а DbCommandInterceptor.ReaderExecuted викликається після того, як запит було надіслано до бази даних.

Кожна пара методів має як синхронні, так і асинхронні варіації. Це дозволяє виконувати асинхронний ввід/вивід, такий як запит токена доступу, як частину перехоплення асинхронної операції з базою даних.

## Приклад: Перехоплення команд для додавання підказок запиту

### Модель

```cs
public class Blog
{
    public int Id { get; set; }
    public string Name { get; set; }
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
        => optionsBuilder
        .LogTo(Console.WriteLine, LogLevel.Information);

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

        var blogs = new[]
        {
            new Blog
            {
                Name = "Blog1",
            },
            new Blog
            {
                Name = "Blog2",
            }
        };

        context.AddRange(blogs);
        await context.SaveChangesAsync();
    }
}
```

Program.cs
```cs
static async Task DoAsync(Func<Task> doIt)
{
    await CreateDatabase();
    await PopulateDatabase();

    await doIt();
}
await DoAsync(To_Do_Sоmething);

async Task To_Do_Sоmething()
{

}
```



IDbCommandInterceptor можна використовувати для зміни SQL перед його надсиланням до бази даних. У цьому прикладі показано, як змінити SQL-запит, щоб включити підказку до запиту.

Часто найскладнішою частиною перехоплення є визначення того, коли команда відповідає запиту, який потрібно змінити. Розбір SQL-запиту – один із варіантів, але він, як правило, ненадійний. Інший варіант – використовувати теги запитів EF Core для позначення кожного запиту, який потрібно змінити. Наприклад:

```cs
static async Task DoAsync(Func<Task> doIt)
{
    //await CreateDatabase();
    //await PopulateDatabase();

    await doIt();
}
await DoAsync(ReadBlogs);

async Task ReadBlogs()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    var query1 = context.Blogs.TagWith("Use hint: robust plan");
    Console.WriteLine(query1.ToQueryString());
    var blogs1 = await query1.ToListAsync();

    Console.WriteLine();

    var query2 = context.Blogs;
    Console.WriteLine(query2.ToQueryString());
    var blogs2 = await query2.ToListAsync();
}
```
```
info: 26.11.2056 17:09:43.209 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (144ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Use hint: robust plan

      SELECT [b].[Id], [b].[Name]
      FROM [Blogs] AS [b]

info: 26.11.2056 17:09:43.374 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      SELECT [b].[Id], [b].[Name]
      FROM [Blogs] AS [b]
```
Цей тег потім можна виявити в перехоплювачі, оскільки він завжди буде включено як коментар у перший рядок тексту команди. Після виявлення тегу SQL-запит змінюється, щоб додати відповідну підказку:

```cs
public class TaggedQueryCommandInterceptor : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        ManipulateCommand(command);

        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        ManipulateCommand(command);

        return new ValueTask<InterceptionResult<DbDataReader>>(result);
    }

    private static void ManipulateCommand(DbCommand command)
    {
        if (command.CommandText.StartsWith("-- Use hint: robust plan", StringComparison.Ordinal))
        {
            command.CommandText += " OPTION (ROBUST PLAN)";
        }
    }
}
```
Примітка:

* Перехоплювач успадковується від DbCommandInterceptor, щоб уникнути необхідності реалізовувати кожен метод в інтерфейсі перехоплювача.
* Перехоплювач реалізує як методи sync, так і async. Це гарантує, що до синхронних та асинхронних запитів застосовується та сама підказка запиту.
* Перехоплювач реалізує методи Executing, які викликаються EF Core разом зі згенерованим SQL-запитом перед його надсиланням до бази даних. Порівняйте це з методами Executed, які викликаються після повернення виклику бази даних.

Зарегеструємо перхоплювач.

```cs
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .LogTo(Console.WriteLine, LogLevel.Information)
        .AddInterceptors(new TaggedQueryCommandInterceptor());
```

Виконання коду в цьому прикладі генерує наступне, коли запит позначено тегом:

```
info: 26.11.2056 17:12:42.705 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (54ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Use hint: robust plan

      SELECT [b].[Id], [b].[Name]
      FROM [Blogs] AS [b] OPTION (ROBUST PLAN)

    ...
```
З іншого боку, коли запит не позначено тегом, він надсилається до бази даних без змін:

```
    ...

info: 26.11.2026 17:12:42.852 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      SELECT [b].[Id], [b].[Name]
      FROM [Blogs] AS [b]
```

## Приклад: Перехоплення підключення для автентифікації SQL Azure за допомогою AAD

IDbConnectionInterceptor можна використовувати для маніпулювання DbConnection перед тим, як він буде використаний для підключення до бази даних. Це можна використати для отримання токена доступу Azure Active Directory (AAD). Наприклад:

```cs
public class AadAuthenticationInterceptor : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
        => throw new InvalidOperationException("Open connections asynchronously when using AAD authentication.");

    public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        var sqlConnection = (SqlConnection)connection;

        var provider = new AzureServiceTokenProvider();
        // Note: in some situations the access token may not be cached automatically the Azure Token Provider.
        // Depending on the kind of token requested, you may need to implement your own caching here.
        sqlConnection.AccessToken = await provider.GetAccessTokenAsync("https://database.windows.net/", null, cancellationToken);

        return result;
    }
}
```

    Порада

    Microsoft.Data.SqlClient тепер підтримує автентифікацію AAD через рядок підключення. Докладніші відомості див. у розділі SqlAuthenticationMethod.

    Попередження

    Зверніть увагу: перехоплювач (interceptor) генерує виняток, якщо для відкриття з’єднання виконується синхронний виклик. Це пояснюється тим, що не існує неасинхронного методу для отримання маркера доступу (access token), а також немає універсального й простого способу викликати асинхронний метод із неасинхронного контексту без ризику виникнення взаємного блокування (deadlock).

    Попередження

    У деяких ситуаціях маркер доступу може не кешуватися автоматично постачальником маркерів Azure (Azure Token Provider). Залежно від типу запитуваного маркера, можливо, вам доведеться реалізувати власне кешування.

## Приклад: «Лінива» (відкладена) ініціалізація рядка підключення

Рядки підключення часто є статичними даними, що зчитуються з конфігураційного файлу. Їх можна легко передати до UseSqlServer або аналогічного методу під час налаштування DbContext. Однак іноді рядок підключення може змінюватися для кожного екземпляра контексту. Наприклад, кожен орендар у системі з кількома орендарями може мати окремий рядок підключення.

Інтерфейс IDbConnectionInterceptor можна використовувати для обробки динамічних підключень і рядків підключення. Починається це з можливості налаштувати DbContext без будь-якого рядка підключення. Наприклад:

```cs
services.AddDbContext<CustomerContext>(
    b => b.UseSqlServer());
```

Для налаштування з’єднання перед його використанням можна реалізувати один із методів інтерфейсу IDbConnectionInterceptor. ConnectionOpeningAsync — це вдалий вибір, оскільки він дозволяє виконувати асинхронні операції: отримання рядка підключення, пошук токена доступу тощо. Наприклад, уявіть сервіс, прив’язаний до поточного запиту, який «розуміє» поточного орендаря:

```cs
services.AddScoped<ITenantConnectionStringFactory, TestTenantConnectionStringFactory>();
```

    Попередження

    Виконання асинхронного пошуку рядка підключення, токена доступу (access token) або подібних даних щоразу, коли вони потрібні, може призвести до значних затримок. Рекомендується кешувати такі дані й оновлювати їх у кеші лише періодично. Наприклад, маркери доступу часто можна використовувати протягом тривалого часу, перш ніж виникне потреба в їх оновленні.

Це можна впровадити в кожен екземпляр DbContext за допомогою впровадження через конструктор:

```cs
public class CustomerContext : DbContext
{
    private readonly ITenantConnectionStringFactory _connectionStringFactory;

    public CustomerContext(
        DbContextOptions<CustomerContext> options,
        ITenantConnectionStringFactory connectionStringFactory)
        : base(options)
    {
        _connectionStringFactory = connectionStringFactory;
    }

    // ...
}

```
Цей сервіс потім використовується під час створення реалізації перехоплювача для контексту:

```cs
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.AddInterceptors(
        new ConnectionStringInitializationInterceptor(_connectionStringFactory));
```
Нарешті, перехоплювач використовує цю службу, щоб асинхронно отримати рядок підключення та встановити його під час першого використання з’єднання:

```cs
public class ConnectionStringInitializationInterceptor : DbConnectionInterceptor
{
    private readonly ITenantConnectionStringFactory _connectionStringFactory;

    public ConnectionStringInitializationInterceptor(ITenantConnectionStringFactory connectionStringFactory)
    {
        _connectionStringFactory = connectionStringFactory;
    }

    public override InterceptionResult ConnectionOpening(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
        => throw new NotSupportedException("Synchronous connections not supported.");

    public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
        CancellationToken cancellationToken = new())
    {
        if (string.IsNullOrEmpty(connection.ConnectionString))
        {
            connection.ConnectionString = (await _connectionStringFactory.GetConnectionStringAsync(cancellationToken));
        }

        return result;
    }
}
```
    Примітка

    Рядок підключення отримується лише під час першого використання підключення. Після цього використовуватиметься рядок підключення, збережений у об’єкті DbConnection; новий рядок підключення при цьому не шукатиметься.

    Порада

    Цей перехоплювач перевизначає неасинхронний метод ConnectionOpening таким чином, щоб він викидав виняток, оскільки сервіс для отримання рядка підключення має викликатися з асинхронного контексту виконання.

## Приклад: Розширене перехоплення команд для кешування

Перехоплювачі (interceptors) в EF Core можуть:

* Вказати EF Core не виконувати операцію, що перехоплюється
* Змінити результат операції, який повертається до EF Core

У цьому прикладі показано перехоплювач, який використовує ці можливості, щоб діяти як примітивний кеш другого рівня. Для конкретного запиту повертаються кешовані результати, що дозволяє уникнути звернення до бази даних.

    Попередження

    Будьте обережні, змінюючи стандартну поведінку EF Core у такий спосіб.EF Core може поводитися непередбачувано, якщо отримає нетиповий результат, який не зможе коректно обробити. Крім того, цей приклад демонструє концепції перехоплювачів (interceptor); він не призначений для використання як шаблон для надійної реалізації кешу другого рівня.

### Підготовка прикладу

Types.cs
```cs
public class DailyMessage
{
    public int Id { get; set; }
    public string Message { get; set; }
}
```
```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<DailyMessage> DailyMessages { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder
        .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableSensitiveDataLogging();
}
```
Helpers.cs
```cs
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

        context.AddRange(
            new DailyMessage { Message = "Remember: All builds are GA; no builds are RTM." },
            new DailyMessage { Message = "Keep calm and drink tea" });

        await context.SaveChangesAsync();
    }
```

У цьому прикладі застосунок часто виконує запит, щоб отримати найновіше «щоденне повідомлення»:

```cs
    async Task<string> GetDailyMessage(ApplicationDbContext context)
    => (await context.DailyMessages.TagWith("Get_Daily_Message").OrderBy(e => e.Id).LastAsync()).Message;
```
Цей запит позначено спеціальним тегом, щоб його можна було легко виявити в перехоплювачі (інтерцепторі). Ідея полягає в тому, щоб робити запит до бази даних для отримання нового повідомлення лише раз на день. В інших випадках застосунок використовуватиме кешований результат. (У прикладі застосовується затримка в 10 секунд, щоб зімітувати настання нового дня.)

```cs
static async Task DoAsync(Func<Task> doIt)
{
    await doIt();
}
await DoAsync(ReadDailyMessage);

async Task ReadDailyMessage()
{
    // 1. Initialize the database with some daily messages. 
    await CreateDatabase();
    await PopulateDatabase();

    // 2. Query for the most recent daily message. It will be cached for 10 seconds.
    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        Console.WriteLine(await GetDailyMessage(context));
    }

    // 3. Insert a new daily message.
    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        context.Add(new DailyMessage { Message = "Free beer for unicorns" });

        await context.SaveChangesAsync();
    }

    // 4. Cached message is used until cache expires.
    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        Console.WriteLine(await GetDailyMessage(context));
    }

    // 5. Pretend it's the next day.
    Thread.Sleep(10000);
    Console.WriteLine("\nA new day has come.\n");

    // 6. Cache is expired, so the last message will not be queried again.
    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        Console.WriteLine(await GetDailyMessage(context));
    }

    async Task<string> GetDailyMessage(ApplicationDbContext context)
    => (await context.DailyMessages.TagWith("Get_Daily_Message").OrderBy(e => e.Id).LastAsync()).Message;
}
```
На даний момент після ініціалізації отримуємо наступне.

```
info: 27.11.2026 12:06:18.696 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message

      SELECT TOP(1) [d].[Id], [d].[Message]
      FROM [DailyMessages] AS [d]
      ORDER BY [d].[Id] DESC
Keep calm and drink tea
info: 27.11.2026 12:06:18.737 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (4ms) [Parameters=[@p0='Free beer for unicorns' (Nullable = false) (Size = 4000)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      INSERT INTO [DailyMessages] ([Message])
      OUTPUT INSERTED.[Id]
      VALUES (@p0);
info: 27.11.2026 12:06:18.753 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message

      SELECT TOP(1) [d].[Id], [d].[Message]
      FROM [DailyMessages] AS [d]
      ORDER BY [d].[Id] DESC
Free beer for unicorns

A new day has come.

info: 27.11.2026 12:06:28.775 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message

      SELECT TOP(1) [d].[Id], [d].[Message]
      FROM [DailyMessages] AS [d]
      ORDER BY [d].[Id] DESC
Free beer for unicorns
```
Як бачимо поки виконується запит до БД.


### Стан перехоплювача

Цей перехоплювач є «станним» (зберігає стан): він запам’ятовує ідентифікатор і текст останнього запитаного щоденного повідомлення, а також час виконання відповідного запиту. Через такий стан нам також потрібне блокування, оскільки механізм кешування вимагає, щоб один і той самий перехоплювач використовувався кількома екземплярами контексту.

```cs
private readonly object _lock = new object();
private int _id;
private string _message;
private DateTime _queriedAt;
```

### Перед виконанням

У методі Executing (тобто перед зверненням до бази даних) перехоплювач виявляє позначений запит, а потім перевіряє, чи існує для нього кешований результат. Якщо такий результат знайдено, виконання запиту блокується, а натомість використовуються кешовані дані.

```cs
public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
    DbCommand command,
    CommandEventData eventData,
    InterceptionResult<DbDataReader> result,
    CancellationToken cancellationToken = default)
{
    if (command.CommandText.StartsWith("-- Get_Daily_Message", StringComparison.Ordinal))
    {
        lock (_lock)
        {
            if (_message != null
                && DateTime.UtcNow < _queriedAt + new TimeSpan(0, 0, 10))
            {
                command.CommandText = "-- Get_Daily_Message: Skipping DB call; using cache.";
                result = InterceptionResult<DbDataReader>.SuppressWithResult(new CachedDailyMessageDataReader(_id, _message));
            }
        }
    }

    return new ValueTask<InterceptionResult<DbDataReader>>(result);
}
```
Зверніть увагу, як у коді викликається InterceptionResult<TResult>.SuppressWithResult і передається замісний об'єкт DbDataReader, що містить кешовані дані. Після цього повертається об'єкт `InterceptionResult`, що призводить до скасування виконання запиту. Натомість EF Core використовує замісний зчитувач (reader) як джерело результатів запиту.

Цей перехоплювач також змінює текст команди. Така зміна не є обов'язковою, проте вона робить повідомлення в журналі (логах) зрозумілішими. Текст команди не обов'язково має бути коректним SQL-кодом, оскільки сам запит виконуватися не буде.

### Після виконання

Якщо кешоване повідомлення відсутнє або термін його дії минув, наведений вище код не пригнічує результат. Тому EF Core виконає запит у звичайному режимі. Після виконання керування повернеться до методу Executed перехоплювача. На цьому етапі, якщо результат ще не є кешованим об’єктом зчитування, з фактичного об’єкта зчитування витягуються новий ідентифікатор повідомлення та рядок; вони зберігаються в кеші для подальшого використання в цьому запиті.

```cs
public override async ValueTask<DbDataReader> ReaderExecutedAsync(
    DbCommand command,
    CommandExecutedEventData eventData,
    DbDataReader result,
    CancellationToken cancellationToken = default)
{
    if (command.CommandText.StartsWith("-- Get_Daily_Message", StringComparison.Ordinal)
        && !(result is CachedDailyMessageDataReader))
    {
        try
        {
            await result.ReadAsync(cancellationToken);

            lock (_lock)
            {
                _id = result.GetInt32(0);
                _message = result.GetString(1);
                _queriedAt = DateTime.UtcNow;
                return new CachedDailyMessageDataReader(_id, _message);
            }
        }
        finally
        {
            await result.DisposeAsync();
        }
    }

    return result;
}
```
Ось два необхідних класи.

```cs
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Draft;


public class CachingCommandInterceptor : DbCommandInterceptor
{
    #region InterceptorState
    private readonly object _lock = new object();
    private int _id;
    private string _message;
    private DateTime _queriedAt;
    #endregion

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        => throw new InvalidOperationException("Sync interception not implemented; use async queries.");

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.StartsWith("-- Get_Daily_Message", StringComparison.Ordinal))
        {
            lock (_lock)
            {
                if (_message != null
                    && DateTime.UtcNow < _queriedAt + new TimeSpan(0, 0, 10))
                {
                    command.CommandText = "-- Get_Daily_Message: Skipping DB call; using cache.";
                    result = InterceptionResult<DbDataReader>.SuppressWithResult(new CachedDailyMessageDataReader(_id, _message));
                }
            }
        }

        return new ValueTask<InterceptionResult<DbDataReader>>(result);
    }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.StartsWith("-- Get_Daily_Message", StringComparison.Ordinal)
            && !(result is CachedDailyMessageDataReader))
        {
            try
            {
                await result.ReadAsync(cancellationToken);

                lock (_lock)
                {
                    _id = result.GetInt32(0);
                    _message = result.GetString(1);
                    _queriedAt = DateTime.UtcNow;
                    return new CachedDailyMessageDataReader(_id, _message);
                }
            }
            finally
            {
                await result.DisposeAsync();
            }
        }

        return result;
    }
}
```
```cs
using System.Collections;
using System.Data.Common;

namespace Draft;

public class CachedDailyMessageDataReader : DbDataReader
{
    private readonly int _id;
    private readonly string _message;
    private bool _read;

    public CachedDailyMessageDataReader(int id, string message)
    {
        _id = id;
        _message = message;
    }

    public override int FieldCount
        => throw new NotImplementedException();

    public override int RecordsAffected
        => 0;

    public override bool HasRows
        => throw new NotImplementedException();

    public override bool IsClosed
        => throw new NotImplementedException();

    public override int Depth
        => throw new NotImplementedException();

    public override bool Read()
        => _read = !_read;

    public override int GetInt32(int ordinal)
        => _id;

    public override bool IsDBNull(int ordinal)
        => false;

    public override string GetString(int ordinal)
        => _message;

    public override bool GetBoolean(int ordinal)
        => throw new NotImplementedException();

    public override byte GetByte(int ordinal)
        => throw new NotImplementedException();

    public override long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length)
        => throw new NotImplementedException();

    public override char GetChar(int ordinal)
        => throw new NotImplementedException();

    public override long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length)
        => throw new NotImplementedException();

    public override string GetDataTypeName(int ordinal)
        => throw new NotImplementedException();

    public override DateTime GetDateTime(int ordinal)
        => throw new NotImplementedException();

    public override decimal GetDecimal(int ordinal)
        => throw new NotImplementedException();

    public override double GetDouble(int ordinal)
        => throw new NotImplementedException();

    public override Type GetFieldType(int ordinal)
        => throw new NotImplementedException();

    public override float GetFloat(int ordinal)
        => throw new NotImplementedException();

    public override Guid GetGuid(int ordinal)
        => throw new NotImplementedException();

    public override short GetInt16(int ordinal)
        => throw new NotImplementedException();

    public override long GetInt64(int ordinal)
        => throw new NotImplementedException();

    public override string GetName(int ordinal)
        => throw new NotImplementedException();

    public override int GetOrdinal(string name)
        => throw new NotImplementedException();

    public override object GetValue(int ordinal)
        => throw new NotImplementedException();

    public override int GetValues(object[] values)
        => throw new NotImplementedException();

    public override object this[int ordinal]
        => throw new NotImplementedException();

    public override object this[string name]
        => throw new NotImplementedException();

    public override bool NextResult()
        => throw new NotImplementedException();

    public override IEnumerator GetEnumerator()
        => throw new NotImplementedException();
}
```

### Демострація

Змінемо налаштування контексту зарегиствуваши перехоплювач.

```cs

public class ApplicationDbContext : DbContext
{

    private static readonly CachingCommandInterceptor _cachingInterceptor
    = new CachingCommandInterceptor();

    //public DbSet<Blog> Blogs { get; set; }
    public DbSet<DailyMessage> DailyMessages { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder
        .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableSensitiveDataLogging()
        .AddInterceptors(_cachingInterceptor);
}
```
Після ініціалізації БД отримаєм.
```
info: 27.11.2026 12:33:25.170 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message

      SELECT TOP(1) [d].[Id], [d].[Message]
      FROM [DailyMessages] AS [d]
      ORDER BY [d].[Id] DESC
Keep calm and drink tea
info: 27.11.2026 12:33:25.196 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (4ms) [Parameters=[@p0='Free beer for unicorns' (Nullable = false) (Size = 4000)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      INSERT INTO [DailyMessages] ([Message])
      OUTPUT INSERTED.[Id]
      VALUES (@p0);
info: 27.11.2026 12:33:25.204 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (0ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message: Skipping DB call; using cache.
Keep calm and drink tea

A new day has come.

info: 27.11.2026 12:33:35.219 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command)
      Executed DbCommand (4ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      -- Get_Daily_Message

      SELECT TOP(1) [d].[Id], [d].[Message]
      FROM [DailyMessages] AS [d]
      ORDER BY [d].[Id] DESC
Free beer for unicorns
```
Зверніть увагу: згідно з виводом логів, застосунок продовжує використовувати кешоване повідомлення, доки не спливе час очікування (таймаут) — після чого до бази даних знову надсилається запит для отримання нового повідомлення.

## Приклад: Реєстрація статистики запитів до SQL Server

У цьому прикладі показано два перехоплювачі, які спільно працюють над надсиланням статистики запитів SQL Server до журналу програми. Для формування цієї статистики нам потрібен об'єкт IDbCommandInterceptor, який виконує два завдання.

Спершу перехоплювач додаватиме перед командами інструкцію SET STATISTICS IO ON, яка вказує SQL Server надсилати статистику клієнту після того, як набір результатів буде отримано:

```cs
public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
    DbCommand command,
    CommandEventData eventData,
    InterceptionResult<DbDataReader> result,
    CancellationToken cancellationToken = default)
{
    command.CommandText = "SET STATISTICS IO ON;" + Environment.NewLine + command.CommandText;

    return new(result);
}
```
По-друге, перехоплювач (interceptor) реалізує метод DataReaderClosingAsync, який викликається після того, як DbDataReade завершив зчитування результатів, але ще до його закриття. Коли SQL Server надсилає статистику, він розміщує її в другому наборі результатів; на цьому етапі перехоплювач зчитує цей результат, викликаючи метод NextResultAsync, що призводить до завантаження статистики в з’єднання.

```cs
public override async ValueTask<InterceptionResult> DataReaderClosingAsync(
    DbCommand command,
    DataReaderClosingEventData eventData,
    InterceptionResult result)
{
    await eventData.DataReader.NextResultAsync();

    return result;
}
```

Другий перехоплювач (інтерцептор) потрібен для отримання статистики з’єднання та її запису в логер застосунку. Для цього ми скористаємося інтерфейсом IDbConnectionInterceptor, реалізувавши в ньому метод ConnectionCreated. Метод ConnectionCreated викликається одразу після того, як EF Core створює з’єднання, тому його можна використовувати для додаткового налаштування цього з’єднання. У цьому випадку перехоплювач отримує об'єкт ILogger, а потім підписується на подію SqlConnection.InfoMessage, щоб реєструвати повідомлення.

```cs
public override DbConnection ConnectionCreated(ConnectionCreatedEventData eventData, DbConnection result)
{
    var logger = eventData.Context!.GetService<ILoggerFactory>().CreateLogger("InfoMessageLogger");
    ((SqlConnection)eventData.Connection).InfoMessage += (_, args) =>
    {
        logger.LogInformation(1, args.Message);
    };
    return result;
}
```
    Важливо

    Методи ConnectionCreating та ConnectionCreated викликаються лише тоді, коли EF Core створює об’єкт DbConnection. Вони не викликатимуться, якщо об’єкт DbConnection створює сама програма і передає його в EF Core.

## Фільтрація за джерелом команди

Об'єкт CommandEventData, що передається джерелам діагностики та перехоплювачам (інтерцепторам), містить властивість CommandSource, яка вказує, який саме компонент EF створив команду. Цю властивість можна використовувати як фільтр у перехоплювачі. Наприклад, нам може знадобитися перехоплювач, який діє лише на команди, що надходять із SaveChanges:

```cs
public class CommandSourceInterceptor : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        if (eventData.CommandSource == CommandSource.SaveChanges)
        {
            Console.WriteLine($"Saving changes for {eventData.Context!.GetType().Name}:");
            Console.WriteLine();
            Console.WriteLine(command.CommandText);
        }

        return result;
    }
}
```
```cs
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder
        .AddInterceptors(new CommandSourceInterceptor());
```
```cs
static async Task DoAsync(Func<Task> doIt)
{
    await doIt();
}
await DoAsync(SaveDailyMessage);

async Task SaveDailyMessage()
{
    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        context.Add(new DailyMessage { Message = "Free beer for unicorns" });
        context.SaveChanges();
    }
}
```
```
Saving changes for ApplicationDbContext:

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [DailyMessages] ([Message])
OUTPUT INSERTED.[Id]
VALUES (@p0);
```

## Перехоплення SaveChanges

Точки перехоплення для SaveChanges і SaveChangesAsync визначені інтерфейсом ISaveChangesInterceptor. Як і для інших перехоплювачів, для зручності надається базовий клас SaveChangesInterceptor з методами без операцій.

    Порада

    Перехоплювачі є потужними. Однак у багатьох випадках може бути простіше перевизначити метод SaveChanges або використовувати події .NET для SaveChanges, що надаються в DbContext.

### Приклад: перехоплення SaveChanges для аудиту

Файли SaveChanges можна перехопити для створення незалежного аудиторського запису внесених змін.

    Примітка

    Це не є надійним рішенням для аудиту. Це радше спрощений приклад, що використовується для демонстрації особливостей перехоплення.

### Підготовка прикладу

#### Контекст додатку

У прикладі аудиту використовується простий DbContext з блогами та публікаціями.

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
```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
}
```
```cs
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
Пізніше добавимо перхоплюівач.


#### Контекст аудиту

Приклад також містить другий DbContext та модель, що використовуються для бази даних аудиту. 

```cs
public class AuditContext : DbContext
{
    string connectionString = @"Server=(localdb)\mssqllocaldb;Database=AuditMyDB;Trusted_Connection=True;ConnectRetryCount=0";

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(connectionString);

    public DbSet<SaveChangesAudit> SaveChangesAudits { get; set; }

    public class SaveChangesAudit
    {
        public int Id { get; set; }
        public Guid AuditId { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public bool Succeeded { get; set; }
        public string ErrorMessage { get; set; }

        public ICollection<EntityAudit> Entities { get; } = new List<EntityAudit>();
    }

    public class EntityAudit
    {
        public int Id { get; set; }
        public EntityState State { get; set; }
        public string AuditMessage { get; set; }

        public SaveChangesAudit SaveChangesAudit { get; set; }
    }
}
```

#### Додадкові методи і використання без перехоплювача

Helper.cs
```cs
partial class Program
{
    private static async Task CreateDatabases()
    {
        using (var context = new AuditContext())
        {
            Console.WriteLine("Deleting and re-creating database AuditMyDB...");
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
            Console.WriteLine("Done. Database AuditMyDB is clean and fresh.");
        }

        using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
        {
            Console.WriteLine("Deleting and re-creating database MyDB...");
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
            Console.WriteLine("Done. Database MyDB is clean and fresh.");
        }
    }
}
```

Program.cs

```cs

await InsertUpdateAndDeleteSomeEntities();

async Task InsertUpdateAndDeleteSomeEntities()
{
    await CreateDatabases();

    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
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

    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        var blog = await context.Blogs.Include(e => e.Posts).SingleAsync();

        blog.Name = "EF Core Blog";
        context.Remove(blog.Posts.First());
        blog.Posts.Add(new Post { Title = "EF Core 6.0!" });

        await context.SaveChangesAsync();
    }

    // Do an insert that will fail

    using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
    {
        try
        {
            context.Add(new Post { Id = 3, Title = "EF Core 3.1!" });

            await context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            Console.WriteLine(ex?.InnerException?.Message);
        }
    }

    // Look at the audit trail

    using (var context = new AuditContext())
    {
        foreach (var audit in await context.SaveChangesAudits.Include(e => e.Entities).ToListAsync())
        {
            Console.WriteLine(
                $"Audit {audit.AuditId} from {audit.StartTime} to {audit.EndTime} was{(audit.Succeeded ? "" : " not")} successful.");

            foreach (var entity in audit.Entities)
            {
                Console.WriteLine($"  {entity.AuditMessage}");
            }

            if (!audit.Succeeded)
            {
                Console.WriteLine($"  Error: {audit.ErrorMessage}");
            }
        }
    }
}
```

### Перехоплювач

Загальна ідея аудиту за допомогою перехоплювача полягає в наступному:

* Повідомлення аудиту створюється на початку SaveChanges і записується до бази даних аудиту.
* SaveChanges дозволено продовжити
* Якщо виконання SaveChanges проходить успішно, повідомлення аудиту оновлюється, вказуючи на успіх.
* Якщо виконання SaveChanges завершується невдачею або скасовується, повідомлення аудиту оновлюється, щоб відобразити результат.

Перший етап виконується до того, як будь-які зміни будуть надіслані до бази даних; для цього використовуються перевизначення методів ISaveChangesInterceptor.SavingChanges та ISaveChangesInterceptor.SavingChangesAsync.

```cs
public class AuditingInterceptor : ISaveChangesInterceptor
{
    private SaveChangesAudit _audit;

    public async ValueTask<InterceptionResult<int>> SavingChangesAsync(
    DbContextEventData eventData,
    InterceptionResult<int> result,
    CancellationToken cancellationToken = default)
    {
        _audit = CreateAudit(eventData.Context);

        using var auditContext = new AuditContext();

        auditContext.Add(_audit);
        await auditContext.SaveChangesAsync();

        return result;
    }


    public InterceptionResult<int> SavingChanges(
    DbContextEventData eventData,
    InterceptionResult<int> result)
    {
        _audit = CreateAudit(eventData.Context);

        using var auditContext = new AuditContext();
        auditContext.Add(_audit);
        auditContext.SaveChanges();

        return result;
    }

}
```
Перевизначення як синхронних, так і асинхронних методів гарантує, що аудит виконуватиметься незалежно від того, чи викликається SaveChanges, чи SaveChangesAsync. Зауважте також, що асинхронна перевантажена версія методу здатна виконувати неблокуючі асинхронні операції введення-виведення (I/O) з базою даних аудиту. Можливо, варто передбачити викидання винятку із синхронного методу `SaveChanges`, щоб гарантувати, що всі операції введення-виведення з базою даних виконуються асинхронно. Звідси випливає, що застосунок має завжди викликати SaveChangesAsync і ніколи — SaveChanges.

#### Повідомлення для аудиту

Кожен метод перехоплювача (interceptor) має параметр eventData, який містить контекстну інформацію про перехоплювану подію. У цьому випадку поточний DbContext застосунку включається до даних події, які потім використовуються для створення аудиторного повідомлення.


```cs
public class AuditingInterceptor : ISaveChangesInterceptor
{

    // ...

    private static SaveChangesAudit CreateAudit(DbContext context)
    {
        context.ChangeTracker.DetectChanges();

        var audit = new SaveChangesAudit { AuditId = Guid.NewGuid(), StartTime = DateTime.UtcNow };

        foreach (var entry in context.ChangeTracker.Entries())
        {
            var auditMessage = entry.State switch
            {
                EntityState.Deleted => CreateDeletedMessage(entry),
                EntityState.Modified => CreateModifiedMessage(entry),
                EntityState.Added => CreateAddedMessage(entry),
                _ => null
            };

            if (auditMessage != null)
            {
                audit.Entities.Add(new EntityAudit { State = entry.State, AuditMessage = auditMessage });
            }
        }

        return audit;

        string CreateAddedMessage(EntityEntry entry)
            => entry.Properties.Aggregate(
                $"Inserting {entry.Metadata.DisplayName()} with ",
                (auditString, property) => auditString + $"{property.Metadata.Name}: '{property.CurrentValue}' ");

        string CreateModifiedMessage(EntityEntry entry)
            => entry.Properties.Where(property => property.IsModified || property.Metadata.IsPrimaryKey()).Aggregate(
                $"Updating {entry.Metadata.DisplayName()} with ",
                (auditString, property) => auditString + $"{property.Metadata.Name}: '{property.CurrentValue}' ");

        string CreateDeletedMessage(EntityEntry entry)
            => entry.Properties.Where(property => property.Metadata.IsPrimaryKey()).Aggregate(
                $"Deleting {entry.Metadata.DisplayName()} with ",
                (auditString, property) => auditString + $"{property.Metadata.Name}: '{property.CurrentValue}' ");
    }
}

```
Результатом є сутність SaveChangesAudit, що містить колекцію сутностей EntityAudit — по одній для кожної операції вставлення, оновлення або видалення. Після цього перехоплювач (інтерцептор) записує ці сутності до бази даних аудиту.

    Порада

    ToString перевизначається в кожному класі даних події EF Core для створення еквівалентного повідомлення журналу для події.Наприклад, виклик ContextInitializedEventData.ToString генерує "Entity Framework Core 5.0.0 initialized 'BlogsContext' using provider 'Microsoft.EntityFrameworkCore.Sqlite' with options: None".

#### Додавання перехоплювача

Змінемо контекст додадку:

```cs
public class ApplicationDbContext : DbContext
{
    private readonly AuditingInterceptor _auditingInterceptor = new AuditingInterceptor();

    public DbSet<Blog> Blogs { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditingInterceptor);
    } 
}
```
На цьому єтапі можна побачити роботу цієї частини.

#### Виявлення успіху

Об'єкт аудиту зберігається на перехоплювачі, щоб до нього можна було отримати доступ знову після успішного або невдалого виконання функції SaveChanges. Для успішного виконання викликається ISaveChangesInterceptor.SavedChanges або ISaveChangesInterceptor.SavedChangesAsync.

```cs
    public int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        using var auditContext = new AuditContext();

        auditContext.Attach(_audit);
        _audit.Succeeded = true;
        _audit.EndTime = DateTime.UtcNow;

        auditContext.SaveChanges();

        return result;
    }

    public async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        using var auditContext = new AuditContext();

        auditContext.Attach(_audit);
        _audit.Succeeded = true;
        _audit.EndTime = DateTime.UtcNow;

        await auditContext.SaveChangesAsync(cancellationToken);

        return result;
    }

```
Суб'єкт аудиту прив'язаний до контексту аудиту, оскільки він вже існує в базі даних і потребує оновлення. Потім ми встановлюємо властивості Succeeded та EndTime, що позначає ці властивості як змінені, тому SaveChanges надсилатиме оновлення до бази даних аудиту.

#### Виявлення конфліктів збоїв, скасування та паралельних операцій

Звичайні невдачі обробляються так само, як і успіхи, але за допомогою методу ISaveChangesInterceptor.SaveChangesFailed або ISaveChangesInterceptor.SaveChangesFailedAsync. Дані події містять виняток, який був викликаний.

    Примітка

    SaveChangesFailed та SaveChangesFailedAsync викликаються не для кожного винятку. Скасована операція викликає ISaveChangesInterceptor.SaveChangesCanceled або ISaveChangesInterceptor.SaveChangesCanceledAsync. DbUpdateConcurrencyException викликає ISaveChangesInterceptor.ThrowingConcurrencyException або ISaveChangesInterceptor.ThrowingConcurrencyExceptionAsync перед викиданням винятку. Він не викликає SaveChangesFailed або SaveChangesFailedAsync.

```cs
    public void SaveChangesFailed(DbContextErrorEventData eventData)
        => UpdateAudit(eventData.Exception.Message);

    public Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
        => UpdateAuditAsync(eventData.Exception.InnerException.Message, cancellationToken);
```

Перехоплювач аудиту також окремо обробляє скасування. Перехоплювач аудиту також окремо обробляє скасування. Асинхронний зворотний виклик не передає скасований токен операції аудиту, тому результат все одно можна записати.

```cs
    public void SaveChangesCanceled(DbContextEventData eventData)
        => UpdateAudit("SaveChanges was canceled.");

    public Task SaveChangesCanceledAsync(
        DbContextEventData eventData,
        CancellationToken cancellationToken = default)
        => UpdateAuditAsync("SaveChanges was canceled.", CancellationToken.None);
```
Перехоплення паралельного виконання відбувається безпосередньо перед тим, як EF Core викидає виняток, і дозволяє його придушити. Цей перехоплювач фіксує конфлікт і повертає існуючий результат без його придушення.

```cs
    public InterceptionResult ThrowingConcurrencyException(
        ConcurrencyExceptionEventData eventData,
        InterceptionResult result)
    {
        UpdateAudit(eventData.Exception.Message);
        return result;
    }

    public async ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(
        ConcurrencyExceptionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        await UpdateAuditAsync(eventData.Exception.Message, cancellationToken);
        return result;
    }
```
Ці методи потребують наступних.

```cs
    private void UpdateAudit(string errorMessage)
    {
        using var auditContext = new AuditContext();
        UpdateAudit(errorMessage, auditContext);
        auditContext.SaveChanges();
    }

    private async Task UpdateAuditAsync(string errorMessage, CancellationToken cancellationToken)
    {
        using var auditContext = new AuditContext();
        UpdateAudit(errorMessage, auditContext);
        await auditContext.SaveChangesAsync(cancellationToken);
    }

    private void UpdateAudit(string errorMessage, AuditContext auditContext)
    {
        auditContext.Attach(_audit);
        _audit.Succeeded = false;
        _audit.EndTime = DateTime.UtcNow;
        _audit.ErrorMessage = errorMessage;
    }
```
Приклад аудиту містить просту консольну програму, яка вносить зміни до бази даних блогу, а потім відображає створений аудит який ми вже зробили.
Результат показує вміст бази даних аудиту:
```
Deleting and re-creating database AuditMyDB...
Done. Database AuditMyDB is clean and fresh.
Deleting and re-creating database MyDB...
Done. Database MyDB is clean and fresh.
Cannot insert explicit value for identity column in table 'Post' when IDENTITY_INSERT is set to OFF.
Audit 2545cb9c-e59f-4677-969e-ac7e6a1d6af9 from 25.11.2026 12:31:14 to 25.11.2026 12:31:14 was successful.
  Inserting Blog with Id: '-2147482647' Name: 'EF Blog'
  Inserting Post with Id: '-2147482647' BlogId: '-2147482647' Title: 'EF Core 3.1!'
  Inserting Post with Id: '-2147482646' BlogId: '-2147482647' Title: 'EF Core 5.0!'
Audit 1a6cdbc5-ce49-4c65-8312-a114d00a08ed from 25.11.2026 12:31:15 to 25.11.2026 12:31:15 was successful.
  Inserting Post with Id: '-2147482645' BlogId: '1' Title: 'EF Core 6.0!'
  Updating Blog with Id: '1' Name: 'EF Core Blog'
  Deleting Post with Id: '1'
Audit 79832531-e4ae-432a-a12c-a0f188c08658 from 25.11.2026 12:31:15 to 25.11.2026 10:31:15 was not successful.
  Inserting Post with Id: '3' BlogId: '0' Title: 'EF Core 3.1!'
  Error: Cannot insert explicit value for identity column in table 'Post' when IDENTITY_INSERT is set to OFF.
```

### Приклад: Перехоплення для оптимістичного керування паралельним доступом

EF Core підтримує шаблон оптимістичного паралельного доступу, перевіряючи, чи збігається кількість рядків, фактично змінених або видалених під час операції, з очікуваною кількістю. Це часто поєднується з токеном паралельності, тобто значенням стовпця, яке відповідатиме очікуваному значенню лише в тому випадку, якщо рядок не оновлювався з моменту зчитування очікуваного значення.

EF сигналізує про порушення оптимістичного паралелізму, викидаючи виняток DbUpdateConcurrencyException. ISaveChangesInterceptor має методи ThrowingConcurrencyException та ThrowingConcurrencyExceptionAsync, які викликаються перед викиданням винятку DbUpdateConcurrencyException. Ці точки перехоплення дозволяють придушити виняток, можливо, разом з асинхронними змінами бази даних для усунення порушення.

Наприклад, якщо два запити намагаються видалити один і той самий об'єкт майже одночасно, то друге видалення може завершитися невдачею, оскільки рядок у базі даних більше не існує. Це може бути нормально – кінцевим результатом є те, що об’єкт все одно було видалено. Наступний перехоплювач демонструє, як це можна зробити:

```cs
public class SuppressDeleteConcurrencyInterceptor : ISaveChangesInterceptor
{
    public InterceptionResult ThrowingConcurrencyException(
        ConcurrencyExceptionEventData eventData,
        InterceptionResult result)
    {
        if (eventData.Entries.All(e => e.State == EntityState.Deleted))
        {
            Console.WriteLine("Suppressing Concurrency violation for command:");
            Console.WriteLine(((RelationalConcurrencyExceptionEventData)eventData).Command.CommandText);

            return InterceptionResult.Suppress();
        }

        return result;
    }

    public ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(
        ConcurrencyExceptionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
        => new(ThrowingConcurrencyException(eventData, result));
}
```

Варто зазначити кілька речей щодо цього перехоплювача:

* Реалізовано як синхронні, так і асинхронні методи перехоплення. Це важливо, якщо програма може викликати SaveChanges або SaveChangesAsync. Однак, якщо весь код програми асинхронний, тоді потрібно реалізувати лише ThrowingConcurrencyExceptionAsync. Аналогічно, якщо програма ніколи не використовує асинхронні методи бази даних, тоді потрібно реалізувати лише ThrowingConcurrencyException. Загалом це стосується всіх перехоплювачів з методами sync та async.

* Перехоплювач має доступ до об'єктів EntityEntry для сутностей, що зберігаються. У цьому випадку це використовується для перевірки, чи відбувається порушення паралельності для операції видалення.

* Якщо програма використовує постачальника реляційної бази даних, то об'єкт ConcurrencyExceptionEventData можна перетворити на об'єкт RelationalConcurrencyExceptionEventData. Це надає додаткову, реляційно-специфічну інформацію про виконувану операцію з базою даних. У цьому випадку текст реляційної команди виводиться на консоль.

* Повернення InterceptionResult.Suppress() повідомляє EF Core про необхідність придушити дію, яку він збирався виконати, — у цьому випадку, викликати виняток DbUpdateConcurrencyException. Ця здатність змінювати поведінку EF Core, а не просто спостерігати за тим, що робить EF Core, є однією з найпотужніших функцій перехоплювачів.

## Перехоплення матеріалізації

IMaterializationInterceptor підтримує перехоплення до та після створення екземпляра сутності, а також до та після ініціалізації властивостей цього екземпляра.

Перехоплювач може змінювати або замінювати екземпляр сутності в кожній точці. Це дозволяє:

* Встановлення невідображених властивостей або виклик методів, необхідних для перевірки, обчислених значень або прапорців.
* Використання фабрики для створення екземплярів.
* Створення екземпляра сутності, відмінного від того, який зазвичай створює EF, наприклад, екземпляра з кешу або проксі-типу.
* Впровадження сервісів в екземпляр сутності.

    Примітка

    IMaterializationInterceptor — це singleton перехоплювач, тобто один екземпляр спільно використовується всіма екземплярами DbContext.

### Приклад: Прості дії під час створення сутності

Уявіть, що ми хочемо відстежувати час отримання сутності з бази даних, можливо, для того, щоб її можна було відобразити користувачеві, який редагує дані. Для цього ми спочатку визначаємо інтерфейс:

Types.cs
```cs
public interface IHasRetrieved
{
    DateTime Retrieved { get; set; }
}
```
Використання інтерфейсу є поширеним явищем для перехоплювачів, оскільки це дозволяє одному й тому ж перехоплювачу працювати з багатьма різними типами сутностей. Наприклад:

Types.cs
```cs
public class Customer : IHasRetrieved
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? PhoneNumber { get; set; }

    [NotMapped]
    public DateTime Retrieved { get; set; }
}
```

Зверніть увагу, що атрибут [NotMapped] використовується для позначення того, що ця властивість використовується лише під час роботи з сутністю та не повинна зберігатися в базі даних.

Додадково потрібно:

```cs
public class ApplicationDbContext : DbContext
{

    public DbSet<Customer> Customers { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
}
```

Helper.cs
```cs
partial class Program
{
    private static async Task CreateDatabase()
    {
        using (var context = new ApplicationDbContextFactory().CreateDbContext(null))
        {
            Console.WriteLine("Deleting and re-creating database MyDB...");
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
            Console.WriteLine("Done. Database MyDB is clean and fresh.");
        }
    }

    public static async Task PopulateDatabase()
    {
        using var context = new ApplicationDbContextFactory().CreateDbContext(null);

        var customers = new[]
        {
            new Customer 
            {
                Name = "Alex", PhoneNumber = "007"
            },
            new Customer
            {
                Name = "Iren", PhoneNumber = "003"
            }
        };

        context.AddRange(customers);
        await context.SaveChangesAsync();
    }
}

```

Потім перехоплювач повинен реалізувати відповідний метод з IMaterializationInterceptor та встановити отриманий час:

```cs
public class SetRetrievedInterceptor : IMaterializationInterceptor
{
    public object InitializedInstance(MaterializationInterceptionData materializationData, object instance)
    {
        if (instance is IHasRetrieved hasRetrieved)
        {
            hasRetrieved.Retrieved = DateTime.Now;
        }

        return instance;
    }
}
```
Екземпляр цього перехоплювача реєструється під час налаштування DbContext:

```cs
public class ApplicationDbContext : DbContext
{
    private static readonly SetRetrievedInterceptor _setRetrievedInterceptor = new();

    public DbSet<Customer> Customers { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .AddInterceptors(_setRetrievedInterceptor);
}
```

    Порада

    Цей перехоплювач не має стану, що є поширеним явищем, тому створюється один екземпляр, який використовується всіма екземплярами DbContext.

Тепер, щоразу, коли запитується Customer з бази даних, властивість Retrieved буде встановлено автоматично. Наприклад:

```cs
static async Task DoAsync(Func<Task> doIt)
{
    await CreateDatabase();
    await PopulateDatabase();

    await doIt();
}
await DoAsync(ReadCustomer);

async Task ReadCustomer()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    Customer customer = await context.Customers.FirstAsync(c => c.Id == 1);

    Console.WriteLine($"{customer.Id}\t{customer.Name}\t{customer.Retrieved}");
}
```
```
Deleting and re-creating database MyDB...
Done. Database MyDB is clean and fresh.
1       Alex    25.11.2056 19:34:32
```

### Приклад: Впровадження сервісів у сутності

EF Core вже має вбудовану підтримку для впровадження деяких спеціальних сервісів у екземпляри контексту; наприклад, див. Відкладене завантаження без проксі-серверів, яке працює шляхом впровадження сервісу ILazyLoader.

Для узагальнення цього на будь-який сервіс можна використовувати IMaterializationInterceptor. У наступному прикладі показано, як вставити ILogger у сутності таким чином, щоб вони могли виконувати власне логування.

    Примітка

    Впровадження сервісів у сутності пов'язує ці типи сутностей з впровадженими сервісами, що деякі люди вважають антишаблоном.

Як і раніше, інтерфейс використовується для визначення того, що можна зробити.

```cs
public interface IHasLogger
{
    ILogger? Logger { get; set; }
}
```

А типи сутностей, які реєструватимуть дані, повинні реалізовувати цей інтерфейс. Наприклад:

```cs
public class Customer : IHasLogger
{
    private string? _phoneNumber;

    public int Id { get; set; }
    public string Name { get; set; } = null!;

    public string? PhoneNumber
    {
        get => _phoneNumber;
        set
        {
            Logger?.LogInformation(1, $"Updating phone number for '{Name}' from '{_phoneNumber}' to '{value}'.");

            _phoneNumber = value;
        }
    }

    [NotMapped]
    public ILogger? Logger { get; set; }
}
```
Додамо доадкові зміни.

```cs
public class ApplicationDbContext : DbContext
{
    public DbSet<Customer> Customers { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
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

        var customers = new[]
        {
            new Customer 
            {
                Name = "Alex", PhoneNumber = "007"
            },
            new Customer
            {
                Name = "Iren", PhoneNumber = "003"
            }
        };

        context.AddRange(customers);
        await context.SaveChangesAsync();
    }
}
```
Program.cs

```cs

static async Task DoAsync(Func<Task> doIt)
{
    await CreateDatabase();
    await PopulateDatabase();

    await doIt();
}
await DoAsync(UpdatePhoneNumber);

async Task UpdatePhoneNumber()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    Customer customer = await context.Customers.FirstAsync( c => c.Id == 1);

    customer.PhoneNumber = "001";

    await context.SaveChangesAsync();

    Console.WriteLine($"{customer.Id}\t{customer.Name}\t{customer.PhoneNumber}");
}
```
Цього разу перехоплювач має реалізувати IMaterializationInterceptor.InitializedInstance, який викликається після створення кожного екземпляра сутності та ініціалізації значень його властивостей. Перехоплювач отримує ILogger з контексту та ініціалізує ним IHasLogger.Logger:

```cs
using Draft.Models;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Draft;

public class LoggerInjectionInterceptor : IMaterializationInterceptor
{
    private ILogger? _logger;

    public object InitializedInstance(MaterializationInterceptionData materializationData, object instance)
    {
        if (instance is IHasLogger hasLogger)
        {
            _logger ??= materializationData.Context.GetService<ILoggerFactory>().CreateLogger("CustomersLogger");
            hasLogger.Logger = _logger;
        }

        return instance;
    }
}
```
Цього разу для кожного екземпляра DbContext використовується новий екземпляр перехоплювача, оскільки отриманий ILogger може змінюватися для кожного екземпляра DbContext, а ILogger кешується на перехоплювачі:

```cs
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.AddInterceptors(new LoggerInjectionInterceptor());
```
```cs
async Task UpdatePhoneNumber()
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    Customer customer = await context.Customers.FirstAsync( c => c.Id == 1);

    Console.WriteLine($"{customer.Logger}");

    customer.PhoneNumber = "001";

    await context.SaveChangesAsync();

}
```

```
Microsoft.Extensions.Logging.Logger
```
Тепер, щоразу, коли змінюється Customer.PhoneNumber, ця зміна буде записана в журнал програми. Наприклад:

```
info: CustomersLogger[1]
      Updating phone number for 'Alice' from '+1 515 555 0123' to '+1 515 555 0125'.
```

## Перехоплення виразів запиту

IQueryExpressionInterceptor дозволяє перехоплювати дерево виразів LINQ для запиту перед його компіляцією. Це можна використовувати для динамічної зміни запитів таким чином, щоб це застосовувалося до всієї програми.

    Примітка

    IQueryExpressionInterceptor — це singlton перехоплювач, тобто один екземпляр зазвичай використовується спільно всіма екземплярами DbContext.

    Попередження

    Перехоплювачі потужні, але під час роботи з деревами виразів легко зробити помилки. Завжди зважуйте, чи є простіший спосіб досягти бажаного, наприклад, змінити запит безпосередньо.

### Приклад: Впровадження впорядкування в запити для стабільного сортування

#### Підготовка прикладу

```cs
public class Customer 
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? PhoneNumber { get; set; }
    public string City { get; set; }
}
```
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

        var customers = new[]
        {
            new Customer 
            {
                Name = "Alex", PhoneNumber = "007", City = "New York"
            },
            new Customer
            {
                Name = "Iren", PhoneNumber = "003", City = "Los Angeles"
            },
            new Customer
            {
                Name = "John", PhoneNumber = "001", City = "New York"
            },
        };

        context.AddRange(customers);
        await context.SaveChangesAsync();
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
await DoAsync(ShowCustomers);

async Task ShowCustomers()
{
    var customers = await GetPageOfCustomers("City", 0);

    foreach (var customer in customers)
    {
        Console.WriteLine($"{customer.Id}\t{customer.Name}\t{customer.PhoneNumber}\t{customer.City}");
    }
}

```

#### Метод отримання

Розглянемо метод, який повертає сторінку клієнтів:

```cs
static async Task<List<Customer>> GetPageOfCustomers(string sortProperty, int page)
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    var query = context.Customers
        .OrderBy(e => EF.Property<object>(e, sortProperty))
        .Skip(page * 20).Take(20);

    Console.WriteLine(query.ToQueryString());

    return await query.ToListAsync();
}
```
    Порада

    Цей запит використовує метод EF.Property для визначення властивості для сортування. Це дозволяє програмі динамічно передавати назву властивості, що дозволяє сортування за будь-якою властивістю типу сутності. Майте на увазі, що сортування за неіндексованими стовпцями може бути повільним.


```
Deleting and re-creating database MyDB...
Done. Database MyDB is clean and fresh.
DECLARE @__p_0 int = 0;
DECLARE @__p_1 int = 20;

SELECT [c].[Id], [c].[City], [c].[Name], [c].[PhoneNumber]
FROM [Customers] AS [c]
ORDER BY [c].[City]
OFFSET @__p_0 ROWS FETCH NEXT @__p_1 ROWS ONLY
2       Iren    003     Los Angeles
3       John    001     New York
1       Alex    007     New York

```
Це працюватиме добре, якщо властивість, що використовується для сортування, завжди повертає стабільне впорядкування.

Але так буває не завжди. Наприклад, наведений вище запит LINQ генерує в SQLite наступне, якщо виконується сортування за полем Customer.City:

```sql
SELECT [c].[Id], [c].[City], [c].[Name], [c].[PhoneNumber]
FROM [Customers] AS [c]
ORDER BY [c].[City]
OFFSET @__p_0 ROWS FETCH NEXT @__p_1 ROWS ONLY
```
Якщо є кілька клієнтів з однаковим значенням у полі City, порядок запису в результатах цього запиту не буде стабільним. Це може призвести до пропуску або дублювання результатів, коли користувач переглядає дані, переходячи між сторінками.

Поширений спосіб вирішення цієї проблеми — виконання вторинного сортування за первинним ключем. Однак, замість того щоб вручну додавати це до кожного запиту, можна скористатися перехоплювачем (interceptor), який додаватиме вторинне сортування динамічно. Щоб спростити це, ми визначаємо інтерфейс для будь-якої сутності, яка має цілочисельний первинний ключ:

```cs
public interface IHasIntKey
{
    int Id { get; }
}
```
Цей інтерфейс реалізується типами сутностей, що нас цікавлять:

```cs
public class Customer : IHasIntKey
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? City { get; set; }
    public string? PhoneNumber { get; set; }
}
```
Далі нам потрібен перехоплювач, який реалізує IQueryExpressionInterceptor:

```cs

public class KeyOrderingExpressionInterceptor : IQueryExpressionInterceptor
{
    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
        => new KeyOrderingExpressionVisitor().Visit(queryExpression);

    private class KeyOrderingExpressionVisitor : ExpressionVisitor
    {
        private static readonly MethodInfo ThenByMethod
            = typeof(Queryable).GetMethods()
                .Single(m => m.Name == nameof(Queryable.ThenBy) && m.GetParameters().Length == 2);

        protected override Expression VisitMethodCall(MethodCallExpression? methodCallExpression)
        {
            var methodInfo = methodCallExpression!.Method;
            if (methodInfo.DeclaringType == typeof(Queryable)
                && methodInfo.Name == nameof(Queryable.OrderBy)
                && methodInfo.GetParameters().Length == 2)
            {
                var sourceType = methodCallExpression.Type.GetGenericArguments()[0];
                if (typeof(IHasIntKey).IsAssignableFrom(sourceType))
                {
                    var lambdaExpression = (LambdaExpression)((UnaryExpression)methodCallExpression.Arguments[1]).Operand;
                    var entityParameterExpression = lambdaExpression.Parameters[0];

                    return Expression.Call(
                        ThenByMethod.MakeGenericMethod(
                            sourceType,
                            typeof(int)),
                        methodCallExpression,
                        Expression.Lambda(
                            typeof(Func<,>).MakeGenericType(entityParameterExpression.Type, typeof(int)),
                            Expression.Property(entityParameterExpression, nameof(IHasIntKey.Id)),
                            entityParameterExpression));
                }
            }

            return base.VisitMethodCall(methodCallExpression);
        }
    }
}
```

Ймовірно, це виглядає досить складно — і так воно і є! Робота з деревами виразів зазвичай непроста. Давайте розберемося, що тут відбувається:

* По суті, перехоплювач (interceptor) містить у собі об'єкт ExpressionVisitor. Цей відвідувач перевизначає метод VisitMethodCall, який викликається щоразу, коли в дереві виразів запиту відбувається виклик методу.

* Відвідувач перевіряє, чи є це викликом методу OrderBy, який нас цікавить.

* Якщо це так, то відвідувач додатково перевіряє, чи стосується виклик узагальненого методу типу, який реалізує наш інтерфейс IHasIntKey.

* На цьому етапі ми знаємо, що виклик методу має вигляд OrderBy(e => ...). Ми витягуємо лямбда-вираз з цього виклику та отримуємо параметр, який використовується в цьому виразі, тобто e.

* Тепер ми створюємо новий об'єкт MethodCallExpression, використовуючи метод-конструктор Expression.Call. У цьому випадку викликається метод ThenBy(e => e.Id). Ми формуємо його, застосовуючи параметр, отриманий на попередньому кроці, а також звернення до властивості Id інтерфейсу IHasIntKey.

* Вхідними даними для цього виклику є початковий OrderBy(e => ...), тому кінцевим результатом є вираз для OrderBy(e => ...).ThenBy(e => e.Id).

* Цей змінений вираз повертається від відвідувача (visitor), що означає, що LINQ-запит тепер належним чином змінено: до нього додано виклик ThenBy.

* EF Core опрацьовує цей вираз запиту та компілює його у відповідний SQL-код для використовуваної бази даних.

Реєстрація цього перехоплювача. 

```cs
public class ApplicationDbContext : DbContext
{
    private static readonly KeyOrderingExpressionInterceptor _keyOrderingInterceptor = new();
    public DbSet<Customer> Customers { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .AddInterceptors(_keyOrderingInterceptor);
    }
}
```



Виконання GetPageOfCustomers тепер генерує такий SQL:

```sql
Deleting and re-creating database MyDB...
Done. Database MyDB is clean and fresh.
DECLARE @__p_0 int = 0;
DECLARE @__p_1 int = 20;

SELECT [c].[Id], [c].[City], [c].[Name], [c].[PhoneNumber]
FROM [Customers] AS [c]
ORDER BY [c].[City], [c].[Id]
OFFSET @__p_0 ROWS FETCH NEXT @__p_1 ROWS ONLY
2       Iren    003     Los Angeles
1       Alex    007     New York
3       John    001     New York
```
Тепер це завжди забезпечуватиме стабільний порядок, навіть якщо є кілька клієнтів з однаковим містом.

У багатьох випадках того самого результату можна досягти простіше — шляхом безпосередньої зміни запиту. Наприклад:

```cs
static async Task<List<Customer>> GetPageOfCustomers(string sortProperty, int page)
{
    using var context = new ApplicationDbContextFactory().CreateDbContext(null);

    var query = context.Customers
        .OrderBy(e => EF.Property<object>(e, sortProperty))
        .ThenBy(e => e.Id)
        .Skip(page * 20).Take(20);

    Console.WriteLine(query.ToQueryString());

    return await query.ToListAsync();
}

```
У цьому випадку ThenBy просто додається до запиту. Так, можливо, це доведеться робити окремо для кожного запиту, але це просто, легко зрозуміти, і це завжди працюватиме.

## Перехоплення процесу визначення ідентичності

IIdentityResolutionInterceptor дозволяє перехоплювати конфлікти при визначенні ідентичності, коли DbContext починає відстежувати нові екземпляри сутностей.

    Примітка

    Цей перехоплювач наразі викликається лише тоді, коли DbContext.Update, DbContext.Attach та подібні методи використовуються для відстеження об'єктів, які вже відстежуються з тим самим ключем. Він не викликається для об'єктів, що повертаються із запитів.

DbContext може відстежувати лише один екземпляр сутності з будь-яким заданим значенням первинного ключа. Це означає, що кілька екземплярів сутності з однаковим значенням ключа повинні бути перетворені на один екземпляр. Перехоплювач цього типу викликається з існуючим відстежуваним екземпляром та новим екземпляром і повинен застосувати будь-які значення властивостей та зміни зв'язків з нового екземпляра до існуючого екземпляра. Після цього новий екземпляр відкидається.

EF Core надає вбудовану реалізацію, UpdatingIdentityResolutionInterceptor, яка оновлює існуючу відстежувану сутність значеннями з нового екземпляра. Це можна зареєструвати під час налаштування контексту:

```cs
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .AddInterceptors(new UpdatingIdentityResolutionInterceptor());
```

Щоб реалізувати власну логіку розв'язання ідентифікаційних даних, створіть клас, який реалізує IIdentityResolutionInterceptor, та перевизначте метод UpdateTrackedInstance:

```cs
public class CustomIdentityResolutionInterceptor : IIdentityResolutionInterceptor
{
    public void UpdateTrackedInstance(
        IdentityResolutionInterceptionData interceptionData,
        EntityEntry existingEntry,
        object newEntity)
    {
        // Custom logic to merge property values from newEntity into the existing tracked entity
        existingEntry.CurrentValues.SetValues(newEntity);
    }
}
```
