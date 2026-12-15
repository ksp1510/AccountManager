using System.Text;
using AccountManager.Data;
using AccountManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AccountManager.Tests;

public sealed class CsvImportServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly string _logDir;
    private readonly CsvImportService _service;

    public CsvImportServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        _logDir = Path.Combine(Path.GetTempPath(), "am-tests-" + Guid.NewGuid().ToString("N"));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Logging:LogDirectory"] = _logDir })
            .Build();
        _service = new CsvImportService(_db, new LogService(config));
    }

    private Task<ImportResult> Import(string csv) =>
        _service.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)), "test.csv");

    [Fact]
    public async Task InsertsValidRowsAndSkipsInvalidOnes()
    {
        var result = await Import("""
            Account Name,Email,Contact
            Acme,Contact@Acme.com,+1-555-0100
            No Email,,
            ,nobody@example.com,
            Bad Email,not-an-email,
            Beta,beta@example.com,
            """);

        Assert.Equal(5, result.TotalRows);
        Assert.Equal(2, result.Inserted);
        Assert.Equal(3, result.Skipped);
        Assert.Equal(3, result.Errors.Count);

        var acme = await _db.Accounts.SingleAsync(a => a.AccountName == "Acme");
        Assert.Equal("contact@acme.com", acme.Email); // normalised to lower case
        Assert.Equal("+1-555-0100", acme.Contact);
        Assert.Null((await _db.Accounts.SingleAsync(a => a.AccountName == "Beta")).Contact);
    }

    [Fact]
    public async Task UpdatesExistingAccountsAndLogsContactChanges()
    {
        await Import("Account Name,Email,Contact\nAcme,a@acme.com,111\n");

        var result = await Import("""
            Account Name,Email,Contact
            Acme,new@acme.com,222
            """);

        Assert.Equal(0, result.Inserted);
        Assert.Equal(1, result.Updated);
        Assert.Equal(1, result.ContactsUpserted);
        var acme = await _db.Accounts.SingleAsync();
        Assert.Equal("new@acme.com", acme.Email);
        Assert.Equal("222", acme.Contact);
        Assert.Contains("OldContact='111' -> NewContact='222'",
            await File.ReadAllTextAsync(Path.Combine(_logDir, "upserted_contact.log")));
    }

    [Fact]
    public async Task BlankContactDoesNotEraseAnExistingOne()
    {
        await Import("Account Name,Email,Contact\nAcme,a@acme.com,111\n");
        var result = await Import("Account Name,Email,Contact\nAcme,a@acme.com,\n");

        Assert.Equal(0, result.Updated);
        Assert.Equal("111", (await _db.Accounts.SingleAsync()).Contact);
    }

    [Fact]
    public async Task RepeatedNameInOneFileUpdatesInsteadOfDuplicating()
    {
        var result = await Import("Account Name,Email,Contact\nAcme,a@acme.com,\nAcme,b@acme.com,\n");

        Assert.Equal(1, result.Inserted);
        Assert.Equal(1, result.Updated);
        Assert.Equal(1, await _db.Accounts.CountAsync());
    }

    [Fact]
    public async Task MissingFileIsReportedNotThrown()
    {
        var result = await _service.ImportAsync(Path.Combine(_logDir, "missing.csv"));
        Assert.Single(result.Errors);
        Assert.Equal(0, result.TotalRows);
    }

    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("first.last+tag@sub.example.co", true)]
    [InlineData("no-at-sign", false)]
    [InlineData("a@b", false)]
    [InlineData("  ", false)]
    public void ValidatesEmails(string email, bool valid) =>
        Assert.Equal(valid, CsvImportService.IsValidEmail(email));

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        if (Directory.Exists(_logDir)) Directory.Delete(_logDir, recursive: true);
    }
}
