# Infrastructure.Data.Abstractions

[![CI](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/actions/workflows/ci.yml/badge.svg)](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/actions/workflows/ci.yml) [![NuGet](https://img.shields.io/nuget/v/Infrastructure.Data.Abstractions)](https://www.nuget.org/packages/Infrastructure.Data.Abstractions) [![NuGet downloads](https://img.shields.io/nuget/dt/Infrastructure.Data.Abstractions)](https://www.nuget.org/packages/Infrastructure.Data.Abstractions) [![License](https://img.shields.io/github/license/m4cm3nz/Infrastructure.Data.Abstractions)](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/LICENSE)

Data access interfaces for .NET 10 (`net10.0`): repository, query and command, unit of work, blob storage, cache and mapper contracts.
Domain and application code depend on these interfaces and infrastructure code implements them, so the inner layers stay free of infrastructure dependencies.
The package contains only interfaces and one attribute, no implementations.

## Installation

```shell
dotnet add package Infrastructure.Data.Abstractions
```

## Quick start

Implement a contract in your infrastructure code. Depend only on the contract in your application code.
This complete console program (`Program.cs`) uses an in-memory store:

```csharp
using Infrastructure.Data.Abstractions;

var store = new InMemoryProductStore();
var id = await store.Add(new Product(Guid.NewGuid(), "Keyboard"));

var service = new ProductService(store);
Console.WriteLine((await service.Find(id)).Name); // Keyboard

public record Product(Guid Id, string Name);

// Infrastructure: implements the contracts.
public class InMemoryProductStore : IAdd<Product, Guid>, IGetById<Product, Guid>
{
    private readonly Dictionary<Guid, Product> items = [];

    public Task<Guid> Add(Product entity)
    {
        items[entity.Id] = entity;
        return Task.FromResult(entity.Id);
    }

    public Task<Product> GetByID(Guid identity) => Task.FromResult(items[identity]);
}

// Application: depends only on the contract it needs.
public class ProductService(IGetById<Product, Guid> products)
{
    public Task<Product> Find(Guid id) => products.GetByID(id);
}
```

## Interfaces

All types are in the `Infrastructure.Data.Abstractions` namespace.

### IRepository\<TEntity, TKey\>

Full CRUD contract for an entity with a typed key. It combines `IQuery<TEntity, TKey>` and `ICommand<TEntity, TKey>`.

```csharp
public class ProductRepository : IRepository<Product, Guid>
{
    public Task<IEnumerable<Product>> GetAll() { ... }
    public Task<IEnumerable<Product>> GetAll(Expression<Func<Product, bool>> predicate) { ... }
    public Task<Product> GetByID(Guid identity) { ... }
    public Task<bool> FindByID(Guid identity) { ... }
    public Task<Guid> Add(Product entity) { ... }
    public Task Update(Product item, Guid identity) { ... }
    public Task DeleteBy(Product entity) { ... }
    public Task DeleteBy(Guid identity) { ... }
}
```

Register and inject:

```csharp
// registration
services.AddScoped<IRepository<Product, Guid>, ProductRepository>();

// injection
public class ProductService(IRepository<Product, Guid> repository) { }
```

### IUnitOfWork

Contract for a unit of work over an ADO.NET connection and transaction (`System.Data`).

| Member | Type |
|---|---|
| `Id` | `Guid` |
| `Transaction` | `IDbTransaction` |
| `GetOpenedConnectionAsync()` | `Task<IDbConnection>` |
| `Begin()`, `Commit()`, `Rollback()` | `void` |
| `Dispose()` (from `IDisposable`) | `void` |

```csharp
public class OrderService(IUnitOfWork uow, IRepository<Order, int> orders)
{
    public async Task PlaceOrder(Order order)
    {
        uow.Begin();
        try
        {
            await orders.Add(order);
            uow.Commit();
        }
        catch
        {
            uow.Rollback();
            throw;
        }
    }
}
```

### IBlobStorage

Upload, download, and check files in a binary store.

```csharp
public class ReportService(IBlobStorage storage)
{
    public async Task SaveReport(Report report, string fileName, CancellationToken cancellationToken)
    {
        await storage.Upload(report, fileName, cancellationToken);
    }

    public async Task<Stream?> LoadReport(string fileName, CancellationToken cancellationToken)
    {
        if (!await storage.ExistsAsync(fileName, cancellationToken))
            return null;

        return await storage.Download(fileName, cancellationToken);
    }
}
```

| Member | Since | Notes |
|---|---|---|
| `Upload<T>(content, fileName)` | 1.0.1 | |
| `Download(fileName)` | 1.0.1 | Returns `Task<Stream>`. |
| `Exists(fileName)` | 1.0.1 | Synchronous. Prefer `ExistsAsync`. |
| `Upload<T>(content, fileName, cancellationToken)` | 10.1.0 | Default implementation calls `Upload<T>(content, fileName)`. |
| `Download(fileName, cancellationToken)` | 10.1.0 | Default implementation calls `Download(fileName)`. |
| `ExistsAsync(fileName, cancellationToken = default)` | 10.1.0 | Default implementation returns `Exists(fileName)`. |

### IDownloadContent

Download a file as `BinaryData`.

| Member | Since | Notes |
|---|---|---|
| `DownloadContent(fileName)` | 2.1.0 | |
| `DownloadContent(fileName, cancellationToken)` | 10.1.0 | Default implementation calls `DownloadContent(fileName)`. |

The 10.1.0 members are default interface methods, so existing implementations compile without changes. The default implementations ignore the `CancellationToken`. Override them to get true asynchronous and cancellable behavior. In this example, `BlobContainerClient` comes from the Azure.Storage.Blobs package:

```csharp
public class AzureBlobStorage(BlobContainerClient container) : IBlobStorage, IDownloadContent
{
    // existing members: Upload<T>, Download, Exists, DownloadContent ...

    public async Task<bool> ExistsAsync(string fileName, CancellationToken cancellationToken = default)
        => await container.GetBlobClient(fileName).ExistsAsync(cancellationToken);
}
```

Call the new members through the interface type (`IBlobStorage`, `IDownloadContent`). A default interface method is not visible on the implementing class unless the class declares it.

### IBlobStorageRepository\<TEntity\>

Typed access to entities stored as blobs, with a work queue. The interface does not define when queued work runs: that is up to the implementation.

| Member | Type |
|---|---|
| `AddQueuedWork(TEntity entity)` | `void` |
| `GetByKey(string key)` | `Task<TEntity>` |

```csharp
public class DocumentService(IBlobStorageRepository<Document> repository)
{
    public async Task<Document> Load(string key)
    {
        return await repository.GetByKey(key);
    }
}
```

### ICacheProvider

Key-based cache abstraction.

| Member | Type |
|---|---|
| `Get<T>(string key)` | `Task<T>` |
| `Add<T>(T @object, string key)` | `Task` |
| `Remove(string key)` | `Task` |
| `Invalidate(string key)` | `Task` |

```csharp
public class CachedProductService(
    IRepository<Product, Guid> repository,
    ICacheProvider cache)
{
    public async Task<Product> GetProduct(Guid id)
    {
        var key = $"product:{id}";
        var cached = await cache.Get<Product>(key);
        if (cached is not null) return cached;

        var product = await repository.GetByID(id);
        await cache.Add(product, key);
        return product;
    }
}
```

### ISimpleMapper\<TIn, TOut\>

One-way mapping between two types, with one member: `TOut Map(TIn @in)`.

```csharp
public class ProductMapper : ISimpleMapper<ProductDto, Product>
{
    public Product Map(ProductDto dto) => new Product(dto.Id, dto.Name);
}
```

### SensitiveDataAttribute

Marks properties that contain sensitive information. It applies to properties only. The package does not read the attribute: your logging, serialization or audit code decides what to do with the marked properties.

```csharp
public class Customer
{
    public string Name { get; set; } = "";

    [SensitiveData]
    public string TaxId { get; set; } = "";

    [SensitiveData]
    public string CardNumber { get; set; } = "";
}

// find the marked properties
var sensitive = typeof(Customer).GetProperties()
    .Where(p => p.IsDefined(typeof(SensitiveDataAttribute), inherit: true));
```

## Composing granular contracts

All query and command interfaces are available individually so you can expose only what a consumer needs:

```csharp
// read-only service dependency
public class OrderReportService(IGetAll<Order> orders) { }

// write-only service dependency
public class ImportService(IAdd<Product, Guid> products) { }
```

Available granular interfaces:

| Interface | Member | Returns |
|---|---|---|
| `IGetAll<TEntity>` | `GetAll()` | `Task<IEnumerable<TEntity>>` |
| `IGetAllByExpression<TEntity>` | `GetAll(Expression<Func<TEntity, bool>> predicate)` | `Task<IEnumerable<TEntity>>` |
| `IGetById<TEntity, TKey>` | `GetByID(TKey identity)` | `Task<TEntity>` |
| `IFindByID<TKey>` | `FindByID(TKey identity)` | `Task<bool>` |
| `IAdd<TEntity, TKey>` | `Add(TEntity entity)` | `Task<TKey>` |
| `IUpdate<TEntity, TKey>` | `Update(TEntity item, TKey identity)` | `Task` |
| `IDelete<TEntity>` | `DeleteBy(TEntity entity)` | `Task` |
| `IDeleteById<TKey>` | `DeleteBy(TKey identity)` | `Task` |

Composite interfaces:

| Interface | Combines |
|---|---|
| `IQuery<TEntity, TKey>` | `IGetAll<TEntity>`, `IGetAllByExpression<TEntity>`, `IGetById<TEntity, TKey>`, `IFindByID<TKey>` |
| `ICommand<TEntity, TKey>` | `IAdd<TEntity, TKey>`, `IUpdate<TEntity, TKey>`, `IDelete<TEntity>`, `IDeleteById<TKey>` |
| `IRepository<TEntity, TKey>` | `IQuery<TEntity, TKey>`, `ICommand<TEntity, TKey>` |

Every query interface derives from the empty marker interface `IQuery`, every command interface from `ICommand`, and every repository interface from `IRepository`.

## Compatibility and versioning

| Package version | Target framework | Status |
|---|---|---|
| 10.x | net10.0 | Supported |
| 8.x | net8.0 | Not supported (.NET 8 support ended on 2026-11-10) |
| 6.x | net6.0 | Not supported (.NET 6 support ended on 2024-11-12) |
| 2.x | net5.0 | Not supported (.NET 5 support ended on 2022-05-10) |
| 1.x | netstandard2.1 | Not supported |

The major version follows the .NET version (8.x → net8.0, 10.x → net10.0). Minor and patch versions follow
Semantic Versioning: they never break the public API. Breaking changes only ship in a major version, are listed
under "Breaking changes" in the [CHANGELOG](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/CHANGELOG.md), and come with migration notes. Members are marked
`[Obsolete]` for at least one minor version before they are removed.

Versions 1.x and 2.x were published before this policy.

## Migration

### From 8.x to 10.x: typed-key interfaces

Since 10.0.0, the `dynamic`-based interfaces (`IRepository<TEntity>`, `IQuery<TEntity>`, `ICommand<TEntity>`, `IGetById<TEntity>`, `IFindByID`, `IAdd<TEntity>`, `IUpdate<TEntity>`, `IDeleteById`) are still present but marked `[Obsolete]`. Existing code compiles with a warning. Migrate by adding the key type:

```csharp
// before
public class OrderRepository : IRepository<Order> { ... }

// after
public class OrderRepository : IRepository<Order, int> { ... }
```

| Obsolete interface | Replacement |
|---|---|
| `IRepository<TEntity>` | `IRepository<TEntity, TKey>` |
| `IQuery<TEntity>` | `IQuery<TEntity, TKey>` |
| `ICommand<TEntity>` | `ICommand<TEntity, TKey>` |
| `IGetById<TEntity>` | `IGetById<TEntity, TKey>` |
| `IFindByID` | `IFindByID<TKey>` |
| `IAdd<TEntity>` (returns `Task<dynamic>`) | `IAdd<TEntity, TKey>` (returns `Task<TKey>`) |
| `IUpdate<TEntity>` | `IUpdate<TEntity, TKey>` |
| `IDeleteById` | `IDeleteById<TKey>` |

The obsolete interfaces will be removed in a future major release.

## Building and testing

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). No database, emulator or other service is needed.

```shell
git clone https://github.com/m4cm3nz/Infrastructure.Data.Abstractions.git
cd Infrastructure.Data.Abstractions
dotnet build
dotnet pack Infrastructure.Data.Abstractions/Infrastructure.Data.Abstractions.csproj -c Release
```

`dotnet pack` runs package validation: it fails when the public API breaks compared with the last published 10.x version.

Run the tests with `dotnet test`. The `Infrastructure.Data.Abstractions.UnitTests` project (NUnit 5) checks the default interface methods: each one delegates to the old members, and an override runs instead of the default. CI runs `dotnet restore`, `dotnet build` and `dotnet test` on every push and pull request to `master`.

## Contributing

Contributions are welcome. See [CONTRIBUTING.md](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/CONTRIBUTING.md).

## License

MIT. See [LICENSE](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/LICENSE).
