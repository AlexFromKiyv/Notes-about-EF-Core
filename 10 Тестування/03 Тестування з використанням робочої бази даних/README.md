# Тестування з використанням вашої робочої системи баз даних

На цій сторінці ми розглядаємо методи написання автоматизованих тестів, які взаємодіють із тією ж системою баз даних, що використовується в робочому середовищі (продакшені). Існують альтернативні підходи до тестування, за яких робоча система баз даних замінюється тестовими дублерами; докладнішу інформацію див. на сторінці огляду тестування. Зауважте, що тестування з використанням бази даних, відмінної від тієї, що застосовується в робочому середовищі (наприклад, SQLite), тут не розглядається, оскільки така база даних слугує «тестовим дублером»; цей підхід описано в розділі «Тестування без використання робочої системи баз даних». Головна складність під час тестування з використанням реальної бази даних полягає в забезпеченні належної ізоляції тестів, щоб вони не заважали одне одному — незалежно від того, виконуються вони паралельно чи послідовно.

```
Підказка

На цій сторінці представлено методи, характерні для xUnit, проте схожі підходи існують і в інших фреймворках для тестування, зокрема в NUnit.
```

## Налаштування системи баз даних

Більшість сучасних систем баз даних можна легко встановити як у середовищах безперервної інтеграції (CI), так і на комп’ютерах розробників. Хоча часто нескладно встановити базу даних за допомогою стандартного механізму інсталяції, для більшості поширених баз даних існують готові до використання образи Docker, які значно спрощують процес встановлення, особливо в середовищах CI (безперервної інтеграції). Такі бібліотеки, як Testcontainers, можуть ще більше спростити цей процес, автоматично керуючи контейнеризованими екземплярами баз даних під час тестування. Для середовища розробки GitHub Workspaces, Dev Container дозволяє налаштувати всі необхідні служби та залежності — включно з базою даних. Хоча це потребує початкових вкладень у налаштування, після завершення цього етапу ви отримуєте готове до роботи середовище тестування і можете зосередитися на важливіших речах.

У певних випадках для баз даних існують спеціальні редакції або версії, які можуть бути корисними для тестування. Під час роботи з SQL Server можна використовувати LocalDB для локального виконання тестів, що майже не потребує налаштування: екземпляр бази даних запускається за запитом, що дозволяє заощадити ресурси на менш потужних комп’ютерах розробників. Однак LocalDB має й певні недоліки:

* Це не підтримує всього того, що підтримує SQL Server Developer Edition.
* Це доступно лише в Windows.
* Під час першого тестового запуску можливі затримки, оскільки служба в цей час розгортається.

Зазвичай ми рекомендуємо встановлювати SQL Server Developer edition, а не LocalDB, оскільки ця версія містить повний набір функцій SQL Server, а сам процес встановлення, як правило, дуже простий.

Під час роботи з хмарною базою даних зазвичай доцільно проводити тестування на її локальній версії — це дозволяє як підвищити швидкість, так і зменшити витрати. Наприклад, під час використання SQL Azure у робочому середовищі можна проводити тестування на локально встановленому SQL Server — ці системи дуже схожі (хоча перед переходом до експлуатації все ж варто виконати тестування безпосередньо в SQL Azure). У випадку з Azure Cosmos DB корисним інструментом як для локальної розробки, так і для проведення тестів є емулятор Azure Cosmos DB.

## Підготовка прикладу

Створимо папку MySolution. Створимо рішення. Додамо бібліотеку класів. Додамо проект тестів. 

```
dotnet new sln
dotnet new classlib -o DatabaseService
dotnet new xunit -o DatabaseService.Tests
```
Додамо проекти до рішення

```
dotnet sln add ./DatabaseService/DatabaseService.csproj
dotnet sln add ./DatabaseService.Tests/DatabaseService.Tests.csproj
```
Додамо посилання.

``` 
dotnet add ./DatabaseService.Tests/DatabaseService.Tests.csproj reference ./DatabaseService/DatabaseService.csproj
```

Перейдемо до папки проекту DatabaseService та додамо пакети

```
dotnet add package Microsoft.EntityFrameworkCore -v 9.0.19
dotnet add package Microsoft.EntityFrameworkCore.SqlServer -v 9.0.19
```
Відкриемо рішення в VisualStudio.

Додамо класи в проект DatabaseService.

```cs
namespace DatabaseService;

public class Blog
{
    public int BlogId { get; set; }
    public string Name { get; set; }
    public string Url { get; set; }
}
```
```cs
using Microsoft.EntityFrameworkCore;

namespace DatabaseService;

public class ApplicationDbContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }
}
```

Додамо клас

```cs
using Microsoft.EntityFrameworkCore;

namespace DatabaseService;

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



## Створення, наповнення та керування тестовою базою даних

Після встановлення бази даних ви можете почати використовувати її у своїх тестах. У найпростіших випадках набір тестів використовує єдину базу даних, спільну для кількох тестів у різних тестових класах; тому потрібен певний механізм, який гарантує, що база даних буде створена та наповнена початковими даними рівно один раз протягом усього процесу виконання тестів. 

У Xunit це можна реалізувати за допомогою фікстури класу (class fixture), яка представляє базу даних і є спільною для кількох запусків тестів. Додамо до тестового проекту:

```cs
using Microsoft.EntityFrameworkCore;

namespace DatabaseService.Tests;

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
Під час ініціалізації описаного вище фікстури (fixture) викликається метод EnsureDeleted(), який видаляє базу даних (якщо вона залишилася після попереднього запуску), а потім — EnsureCreated(), що створює її відповідно до актуальної конфігурації моделі (детальніше про ці методи див. у документації). Після створення бази даних фікстура заповнює її початковими даними, які можуть використовувати наші тести. Варто приділити певний час обмірковуванню початкових даних, оскільки їх зміна в майбутньому для нового тесту може призвести до того, що наявні тести перестануть проходити.

Щоб використати фікстуру в тестовому класі, достатньо реалізувати інтерфейс IClassFixture для вашого типу фікстури, і xUnit впровадить її у ваш конструктор:

```cs
public class DatabaseConectionTests : IClassFixture<TestDatabaseFixture>
{
    public TestDatabaseFixture Fixture { get; }
    public DatabaseConectionTests(TestDatabaseFixture fixture)
    {
        Fixture = fixture;
    }
}
```

Ваш тестовий клас тепер має властивість Fixture, яку тести можуть використовувати для створення повнофункціонального екземпляра контексту:

```cs
    
  [Fact]
  public void CanConnectToDatabase()
  {
      using var context = Fixture.CreateContext();
      // Check if the database can be connected
      Assert.True(context.Database.CanConnect());
  }
```

Аналогічно створимо тест для тестування роботи контекту.

```cs
namespace DatabaseService.Tests;

public class BloggingControllerTests : IClassFixture<TestDatabaseFixture>
{
    public TestDatabaseFixture Fixture { get; }

    public BloggingControllerTests(TestDatabaseFixture fixture)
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

}
```
Насамкінець, ви, можливо, помітили використання механізму блокування в наведеній вище логіці створення фікстури. Якщо фікстура використовується лише в одному тестовому класі, xUnit гарантує, що вона буде ініціалізована рівно один раз. Проте часто виникає потреба використовувати одну й ту саму фікстуру бази даних у кількох тестових класах. Хоча xUnit пропонує механізм «фікстур колекцій» (collection fixtures), він унеможливлює паралельне виконання тестових класів, що негативно впливає на швидкість їхнього проходження. Щоб безпечно реалізувати це за допомогою фікстури класу (class fixture) в xUnit, ми використовуємо механізм блокування під час створення та наповнення бази даних, а також застосовуємо статичний прапорець, аби гарантувати, що ці дії ніколи не виконуватимуться двічі.

Додамо метод до BloggingController та ще один тест:

```cs
    public async Task<int> GetCount()
    {
        return await context.Blogs.CountAsync();
    }
```

```cs
    [Fact]
    public async Task GetCountOfBlog()
    {
        using var context = Fixture.CreateContext();
        var controller = new BloggingController(context);
        var count = await controller.GetCount();
        Assert.Equal(2, count);
    }
```


## Тести, що змінюють дані

У наведеному вище прикладі розглянуто тест, який лише зчитує дані. З погляду ізоляції тестів це найпростіший випадок: оскільки жодні дані не змінюються, взаємовплив тестів неможливий. Натомість тести, які змінюють дані, є більш проблемними, оскільки можуть впливати одне на одного. Поширений підхід до ізоляції тестів, які виконують запис даних, полягає в тому, щоб обгорнути тест у транзакцію, яка після завершення тесту відкочується. Оскільки в базу даних насправді нічого не записується, інші тести не бачать жодних змін, завдяки чому вдається уникнути взаємного впливу. 

Ось метод, який додає блог до нашої бази даних:

```cs
    public async Task<int> AddBlog(string name, string url)
    {
        var blog = new Blog { Name = name, Url = url };
        context.Blogs.Add(blog);
        return await context.SaveChangesAsync();
    }
```
Ми можемо протестувати цей метод за допомогою наступного:

```cs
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
```
Кілька зауважень щодо наведеного вище тестового коду:

* Ми розпочинаємо транзакцію, щоб гарантувати, що наведені нижче зміни не будуть зафіксовані в базі даних і не вплинуть на інші тести. Оскільки транзакція ніколи не фіксується, вона автоматично скасовується наприкінці тесту, коли екземпляр контексту знищується.
* Після внесення бажаних змін ми очищаємо механізм відстеження змін екземпляра контексту за допомогою методу ChangeTracker.Clear. Це гарантує, що надалі ми дійсно завантажимо дані блогу з бази даних. Натомість ми могли б використати два екземпляри контексту, але тоді довелося б подбати про те, щоб обидва екземпляри використовували одну й ту саму транзакцію.
* Можливо, варто розпочинати транзакцію вже в методі CreateContext фікстури — тоді тести отримуватимуть екземпляр контексту, який уже перебуває в стані транзакції та готовий до внесення змін. Це допоможе уникнути ситуацій, коли про транзакцію випадково забувають, що призводить до взаємного впливу тестів — проблему, яку згодом може бути важко діагностувати. Також варто розділити тести, що виконують лише читання, і тести, що виконують запис, на різні тестові класи.

## Тести, що явно керують транзакціями

Є ще одна категорія тестів, яка створює додаткові труднощі: тести, які змінюють дані, а також явно керують транзакціями. Оскільки бази даних зазвичай не підтримують вкладені транзакції, використовувати їх для ізоляції (як описано вище) неможливо, адже транзакції мають бути зарезервовані для реального коду продукту. Хоча такі тести трапляються рідше, їх необхідно обробляти особливим чином: після кожного тесту слід повертати базу даних до початкового стану, а паралельне виконання потрібно вимкнути, щоб тести не заважали один одному.

Розгляньмо як приклад такий метод :

```cs
    public async Task<int> UpdateBlogUrlByName(string name, string newUrl)
    {
        // Note: it isn't usually necessary to start a transaction for updating. This is done here for illustration purposes only.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);


        var blog = await context.Blogs.FirstOrDefaultAsync(b => b.Name == name  );
        if (blog == null)
        {
            return 0;
        }

        blog.Url = newUrl;
        int count = await context.SaveChangesAsync();

        await transaction.CommitAsync();

        return count;
    }
```

Припустімо, що з певних причин метод вимагає використання транзакції з рівнем ізоляції serializable (хоча зазвичай це не так). Як наслідок, ми не можемо використовувати транзакцію для забезпечення ізоляції тестів. Оскільки тест фактично вноситиме зміни до бази даних, ми визначимо ще одну фікстуру з власною, окремою базою даних — щоб гарантувати, що ми не завадимо іншим тестам, наведеним вище:

```cs
using Microsoft.EntityFrameworkCore;

namespace DatabaseService.Tests;

public class TransactionalTestDatabaseFixture
{
    private const string ConnectionString = @"Server=(localdb)\mssqllocaldb;Database=TransactionalMyDB;Trusted_Connection=True;ConnectRetryCount=0";

    public ApplicationDbContext CreateContext()
        => new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(ConnectionString)
                .Options);

    public TransactionalTestDatabaseFixture()
    {
        using var context = CreateContext();
        context.Database.EnsureDeleted();
        context.Database.EnsureCreated();

        Cleanup();
    }

    public void Cleanup()
    {
        using var context = CreateContext();

        context.Blogs.RemoveRange(context.Blogs);

        context.AddRange(
            new Blog { Name = "Blog1", Url = "http://blog1.com" },
            new Blog { Name = "Blog2", Url = "http://blog2.com" });
        context.SaveChanges();
    }
}
```
Ця фікстура схожа на ту, що використовувалася вище, але, зокрема, містить метод Cleanup; ми будемо викликати його після кожного тесту, щоб переконатися, що база даних скинута до початкового стану.

Якщо ця фікстура використовуватиметься лише одним тестовим класом, ми можемо посилатися на нєї як на фікстуру класу, як зазначено вище – xUnit не розпаралелює тести в межах одного класу (докладніше про колекції тестів та розпаралелювання читайте в документації xUnit). Однак, якщо ми хочемо спільно використовувати цю фікстуру між кількома класами, ми повинні переконатися, що ці класи не працюють паралельно, щоб уникнути будь-яких перешкод. Однак, якщо ми хочемо спільно використовувати цей фікстуру між кількома класами, ми повинні переконатися, що ці класи не працюють паралельно, щоб уникнути будь-яких перешкод. Для цього ми використовуватимемо його як фікстуру колекції xUnit, а не як фікстуру класу.

Спочатку ми визначаємо колекцію тестів, яка посилається на нашу фікстуру та буде використовуватися всіма транзакційними класами тестів, які її потребують:

```cs
[CollectionDefinition("TransactionalTests")]
public class TransactionalTestsCollection : ICollectionFixture<TransactionalTestDatabaseFixture>
{
}
```
Тепер ми посилаємося на колекцію тестів у нашому класі test та приймаємо фікстуру в конструкторі, як і раніше:

```cs
namespace DatabaseService.Tests;

[Collection("TransactionalTests")]
public class TransactionalBloggingControllerTest : IDisposable
{
    public TransactionalBloggingControllerTest(TransactionalTestDatabaseFixture fixture)
    => Fixture = fixture;

    public TransactionalTestDatabaseFixture Fixture { get; }

}
```
Нарешті, ми робимо наш тестовий клас таким, що реалізує інтерфейс для звільнення ресурсів (disposable), забезпечуючи виклик методу очищення (Cleanup) після кожного тесту:

```cs
namespace DatabaseService.Tests;

[Collection("TransactionalTests")]
public class TransactionalBloggingControllerTest : IDisposable
{
    //...

    public void Dispose()
    => Fixture.Cleanup();
}
```
Зауважте: оскільки xUnit створює екземпляр фікстури колекції (collection fixture) лише один раз, нам не потрібно використовувати механізми блокування під час створення та наповнення бази даних, як ми це робили вище.

```
    Порада

    Якщо у вас є кілька тестових класів із тестами, які змінюють базу даних, ви все одно можете запускати їх паралельно, використовуючи різні фікстури — кожна з яких посилається на власну базу даних. Створення та використання багатьох тестових баз даних не становить проблеми; це варто робити щоразу, коли це доречно.
```

```cs

    [Fact]
    public async Task UpdateBlogUrl()
    {
        using (var context = Fixture.CreateContext())
        {
            var controller = new BlogRepo(context);
            await controller.UpdateBlogUrlByName("Blog2", "http://blog2_updated.com");
        }

        using (var context = Fixture.CreateContext())
        {
            var blog = await context.Blogs.SingleAsync(b => b.Name == "Blog2");
            Assert.Equal("http://blog2_updated.com", blog.Url);
        }
    }
```

## Ефективне створення бази даних

У наведених вище прикладах ми використовували EnsureDeleted() та EnsureCreated() перед запуском тестів, щоб гарантувати наявність актуальної тестової бази даних. Ці операції можуть бути дещо повільними в певних базах даних, що може бути проблемою, оскільки ви повторюєте зміни коду та повторно запускаєте тести знову і знову. У такому разі можна тимчасово закоментувати виклик EnsureDeleted у конструкторі вашої фікстури: завдяки цьому одна й та сама база даних використовуватиметься повторно під час різних запусків тестів. Якщо це так, ви можете тимчасово закоментувати EnsureDeleted у конструкторі вашого фікстура: це дозволить повторно використовувати ту саму базу даних у різних тестових запусках.

Недоліком цього підходу є те, що якщо ви зміните модель EF Core, схема бази даних не буде актуальною, і тести можуть завершитися невдачею. Як наслідок, ми рекомендуємо робити це лише тимчасово, протягом циклу розробки.

## Ефективне очищення бази даних

Вище ми бачили, що коли зміни фактично фіксуються в базі даних, ми повинні очищати базу даних між кожним тестом, щоб уникнути перешкод. У наведеному вище зразку транзакційного тесту ми зробили це, використовуючи EF Core API для видалення вмісту таблиці:

```cs
using var context = CreateContext();

context.Blogs.RemoveRange(context.Blogs);

context.AddRange(
    new Blog { Name = "Blog1", Url = "http://blog1.com" },
    new Blog { Name = "Blog2", Url = "http://blog2.com" });
context.SaveChanges();
```
Зазвичай це не найефективніший спосіб очищення таблиці. Якщо швидкість тестування є важливою, ви можете використовувати необроблений SQL для видалення таблиці:

```sql
DELETE FROM [Blogs];
```
```cs
        context.Database.ExecuteSqlRaw("DELETE FROM Blogs");
```
Ви також можете розглянути можливість використання пакета respawn, який ефективно очищує базу даних. Крім того, вам не потрібно вказувати таблиці, які потрібно очистити, тому ваш код очищення не потрібно оновлювати, коли таблиці додаються до вашої моделі.

## Підсумок

* Під час тестування на реальній базі даних варто розрізняти такі категорії тестів:

    * Тести лише для читання є відносно простими та завжди можуть виконуватися паралельно з тією ж базою даних, не турбуючись про ізоляцію.
    * Тести запису більш проблематичні, але транзакції можна використовувати для забезпечення їх належної ізоляції.
    * Транзакційні тести є найбільш проблематичними, оскільки вимагають логіки для скидання бази даних до початкового стану, а також відключення паралелізації.

* Розділення цих категорій тестів на окремі класи може уникнути плутанини та випадкового втручання між тестами.
* Подумайте заздалегідь про ваші початкові тестові дані та спробуйте написати свої тести таким чином, щоб вони не надто часто ламалися, якщо ці початкові дані змінюються.
* Використовуйте кілька баз даних для паралелізації тестів, які змінюють базу даних, а також, можливо, для забезпечення різних конфігурацій початкових даних.
* Якщо швидкість тестування є важливою, можливо, варто розглянути ефективніші методи створення тестової бази даних та очищення її даних між запусками.
* Завжди пам'ятайте про паралелізацію та ізоляцію тестів.