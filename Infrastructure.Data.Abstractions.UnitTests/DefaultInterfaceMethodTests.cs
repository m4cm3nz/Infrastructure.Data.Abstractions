using System.Text;

namespace Infrastructure.Data.Abstractions.UnitTests;

public class DefaultInterfaceMethodTests
{
    // Implements only the members that existed before the default interface methods.
    private sealed class LegacyBlobStorage : IBlobStorage, IDownloadContent
    {
        public List<(object? Content, string FileName)> Uploads { get; } = [];
        public List<string> Downloads { get; } = [];
        public List<string> ExistsCalls { get; } = [];
        public List<string> DownloadContentCalls { get; } = [];
        public Task UploadResult { get; set; } = Task.CompletedTask;
        public Stream StreamResult { get; set; } = new MemoryStream();
        public bool ExistsResult { get; set; }
        public BinaryData ContentResult { get; set; } = BinaryData.FromString("legacy");

        public Task Upload<T>(T content, string fileName)
        {
            Uploads.Add((content, fileName));
            return UploadResult;
        }

        public Task<Stream> Download(string fileName)
        {
            Downloads.Add(fileName);
            return Task.FromResult(StreamResult);
        }

        public bool Exists(string fileName)
        {
            ExistsCalls.Add(fileName);
            return ExistsResult;
        }

        public Task<BinaryData> DownloadContent(string fileName)
        {
            DownloadContentCalls.Add(fileName);
            return Task.FromResult(ContentResult);
        }
    }

    // Overrides every new member, so it can tell whether the override or the default ran.
    private sealed class ModernBlobStorage : IBlobStorage, IDownloadContent
    {
        public List<string> Calls { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public Stream StreamResult { get; } = new MemoryStream();
        public BinaryData ContentResult { get; } = BinaryData.FromString("modern");

        public Task Upload<T>(T content, string fileName)
        {
            Calls.Add("Upload");
            return Task.CompletedTask;
        }

        public Task Upload<T>(T content, string fileName, CancellationToken cancellationToken)
        {
            Calls.Add("Upload+token");
            Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }

        public Task<Stream> Download(string fileName)
        {
            Calls.Add("Download");
            return Task.FromResult(StreamResult);
        }

        public Task<Stream> Download(string fileName, CancellationToken cancellationToken)
        {
            Calls.Add("Download+token");
            Tokens.Add(cancellationToken);
            return Task.FromResult(StreamResult);
        }

        public bool Exists(string fileName)
        {
            Calls.Add("Exists");
            return false;
        }

        public Task<bool> ExistsAsync(string fileName, CancellationToken cancellationToken = default)
        {
            Calls.Add("ExistsAsync");
            Tokens.Add(cancellationToken);
            return Task.FromResult(true);
        }

        public Task<BinaryData> DownloadContent(string fileName)
        {
            Calls.Add("DownloadContent");
            return Task.FromResult(ContentResult);
        }

        public Task<BinaryData> DownloadContent(string fileName, CancellationToken cancellationToken)
        {
            Calls.Add("DownloadContent+token");
            Tokens.Add(cancellationToken);
            return Task.FromResult(ContentResult);
        }
    }

    // ---- IBlobStorage.Upload<T>(content, fileName, cancellationToken) ----

    [Test]
    public async Task Upload_WithToken_Default_DelegatesToUploadWithSameArguments()
    {
        var storage = new LegacyBlobStorage();
        IBlobStorage blob = storage;
        var content = new { Name = "x" };

        await blob.Upload(content, "a.json", CancellationToken.None);

        Assert.That(storage.Uploads, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(storage.Uploads[0].Content, Is.SameAs(content));
            Assert.That(storage.Uploads[0].FileName, Is.EqualTo("a.json"));
        });
    }

    [Test]
    public void Upload_WithToken_Default_ReturnsTheTaskOfTheLegacyMethod()
    {
        var storage = new LegacyBlobStorage { UploadResult = Task.FromException(new InvalidOperationException("boom")) };
        IBlobStorage blob = storage;

        var task = blob.Upload("c", "a.txt", CancellationToken.None);

        Assert.That(task, Is.SameAs(storage.UploadResult));
    }

    [Test]
    public void Upload_WithToken_Default_IgnoresACanceledToken()
    {
        var storage = new LegacyBlobStorage();
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var task = blob.Upload("c", "a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(task.IsCompletedSuccessfully, Is.True);
            Assert.That(storage.Uploads, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Upload_WithToken_Override_RunsInsteadOfTheDefault()
    {
        var storage = new ModernBlobStorage();
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();

        await blob.Upload("c", "a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(storage.Calls, Is.EqualTo(new[] { "Upload+token" }));
            Assert.That(storage.Tokens, Is.EqualTo(new[] { cts.Token }));
        });
    }

    // ---- IBlobStorage.Download(fileName, cancellationToken) ----

    [Test]
    public async Task Download_WithToken_Default_DelegatesAndReturnsTheSameStream()
    {
        var storage = new LegacyBlobStorage();
        IBlobStorage blob = storage;

        var stream = await blob.Download("a.bin", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stream, Is.SameAs(storage.StreamResult));
            Assert.That(storage.Downloads, Is.EqualTo(new[] { "a.bin" }));
        });
    }

    [Test]
    public void Download_WithToken_Default_IgnoresACanceledToken()
    {
        var storage = new LegacyBlobStorage();
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var task = blob.Download("a.bin", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(task.IsCompletedSuccessfully, Is.True);
            Assert.That(storage.Downloads, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Download_WithToken_Override_RunsInsteadOfTheDefault()
    {
        var storage = new ModernBlobStorage();
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();

        var stream = await blob.Download("a.bin", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(stream, Is.SameAs(storage.StreamResult));
            Assert.That(storage.Calls, Is.EqualTo(new[] { "Download+token" }));
            Assert.That(storage.Tokens, Is.EqualTo(new[] { cts.Token }));
        });
    }

    // ---- IBlobStorage.ExistsAsync(fileName, cancellationToken = default) ----

    [TestCase(true)]
    [TestCase(false)]
    public async Task ExistsAsync_Default_ReturnsTheResultOfExists(bool exists)
    {
        var storage = new LegacyBlobStorage { ExistsResult = exists };
        IBlobStorage blob = storage;

        var result = await blob.ExistsAsync("a.txt", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(exists));
            Assert.That(storage.ExistsCalls, Is.EqualTo(new[] { "a.txt" }));
        });
    }

    [Test]
    public async Task ExistsAsync_Default_WorksWithoutAToken()
    {
        var storage = new LegacyBlobStorage { ExistsResult = true };
        IBlobStorage blob = storage;

        var result = await blob.ExistsAsync("a.txt");

        Assert.That(result, Is.True);
    }

    [Test]
    public void ExistsAsync_Default_IgnoresACanceledToken()
    {
        var storage = new LegacyBlobStorage { ExistsResult = true };
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var task = blob.ExistsAsync("a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(task.IsCompletedSuccessfully, Is.True);
            Assert.That(task.Result, Is.True);
        });
    }

    [Test]
    public async Task ExistsAsync_Override_RunsInsteadOfTheDefault()
    {
        var storage = new ModernBlobStorage();
        IBlobStorage blob = storage;
        using var cts = new CancellationTokenSource();

        var result = await blob.ExistsAsync("a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.True); // the sync Exists of this double returns false
            Assert.That(storage.Calls, Is.EqualTo(new[] { "ExistsAsync" }));
            Assert.That(storage.Tokens, Is.EqualTo(new[] { cts.Token }));
        });
    }

    [Test]
    public async Task ExistsAsync_Override_ReceivesDefaultTokenWhenOmitted()
    {
        var storage = new ModernBlobStorage();
        IBlobStorage blob = storage;

        await blob.ExistsAsync("a.txt");

        Assert.That(storage.Tokens, Is.EqualTo(new[] { default(CancellationToken) }));
    }

    // ---- IDownloadContent.DownloadContent(fileName, cancellationToken) ----

    [Test]
    public async Task DownloadContent_WithToken_Default_DelegatesAndReturnsTheSameContent()
    {
        var storage = new LegacyBlobStorage { ContentResult = BinaryData.FromBytes(Encoding.UTF8.GetBytes("hello")) };
        IDownloadContent downloader = storage;

        var content = await downloader.DownloadContent("a.txt", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(content, Is.SameAs(storage.ContentResult));
            Assert.That(storage.DownloadContentCalls, Is.EqualTo(new[] { "a.txt" }));
        });
    }

    [Test]
    public void DownloadContent_WithToken_Default_IgnoresACanceledToken()
    {
        var storage = new LegacyBlobStorage();
        IDownloadContent downloader = storage;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var task = downloader.DownloadContent("a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(task.IsCompletedSuccessfully, Is.True);
            Assert.That(storage.DownloadContentCalls, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task DownloadContent_WithToken_Override_RunsInsteadOfTheDefault()
    {
        var storage = new ModernBlobStorage();
        IDownloadContent downloader = storage;
        using var cts = new CancellationTokenSource();

        var content = await downloader.DownloadContent("a.txt", cts.Token);

        Assert.Multiple(() =>
        {
            Assert.That(content, Is.SameAs(storage.ContentResult));
            Assert.That(storage.Calls, Is.EqualTo(new[] { "DownloadContent+token" }));
            Assert.That(storage.Tokens, Is.EqualTo(new[] { cts.Token }));
        });
    }
}
