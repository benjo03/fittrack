using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public class PagingTests
{
    [Fact]
    public void Defaults_are_page_1_and_the_default_page_size()
    {
        var request = new PagedRequest();

        Assert.Equal(1, request.Page);
        Assert.Equal(PagingConstants.DefaultPageSize, request.PageSize);
        Assert.Equal(0, request.Skip);
    }

    [Theory]
    [InlineData(1000, PagingConstants.MaxPageSize)]
    [InlineData(101, PagingConstants.MaxPageSize)]
    [InlineData(100, 100)]
    [InlineData(1, 1)]
    [InlineData(0, PagingConstants.DefaultPageSize)]
    [InlineData(-7, PagingConstants.DefaultPageSize)]
    public void Page_size_is_capped_and_corrected(int requested, int expected)
    {
        var request = new PagedRequest { PageSize = requested };

        Assert.Equal(expected, request.PageSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Page_below_one_becomes_one(int requested)
    {
        var request = new PagedRequest { Page = requested };

        Assert.Equal(1, request.Page);
    }

    [Fact]
    public void Skip_is_computed_from_page_and_size_and_never_overflows()
    {
        Assert.Equal(40, new PagedRequest { Page = 3, PageSize = 20 }.Skip);
        Assert.Equal(int.MaxValue, new PagedRequest { Page = int.MaxValue, PageSize = PagingConstants.MaxPageSize }.Skip);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(45, 20, 3)]
    public void Total_pages_rounds_up(int totalCount, int pageSize, int expectedPages)
    {
        var result = new PagedResult<int> { Items = [], Page = 1, PageSize = pageSize, TotalCount = totalCount };

        Assert.Equal(expectedPages, result.TotalPages);
    }

    private static FitTrackDbContext CreateInMemoryContext() =>
        new(new DbContextOptionsBuilder<FitTrackDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task ToPagedResultAsync_returns_the_requested_slice_and_the_total()
    {
        await using var context = CreateInMemoryContext();
        context.MuscleGroups.AddRange(Enumerable.Range(1, 45).Select(i => new MuscleGroup { Name = $"Group {i:00}" }));
        await context.SaveChangesAsync();

        var result = await context.MuscleGroups
            .OrderBy(group => group.Name)
            .Select(group => group.Name)
            .ToPagedResultAsync(new PagedRequest { Page = 2, PageSize = 20 });

        Assert.Equal(20, result.Items.Count);
        Assert.Equal("Group 21", result.Items[0]);
        Assert.Equal("Group 40", result.Items[^1]);
        Assert.Equal(45, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.Equal(2, result.Page);
    }

    [Fact]
    public async Task ToPagedResultAsync_returns_the_short_last_page_and_an_empty_page_past_the_end()
    {
        await using var context = CreateInMemoryContext();
        context.MuscleGroups.AddRange(Enumerable.Range(1, 45).Select(i => new MuscleGroup { Name = $"Group {i:00}" }));
        await context.SaveChangesAsync();
        var ordered = context.MuscleGroups.OrderBy(group => group.Name);

        var last = await ordered.ToPagedResultAsync(new PagedRequest { Page = 3, PageSize = 20 });
        var beyond = await ordered.ToPagedResultAsync(new PagedRequest { Page = 9, PageSize = 20 });

        Assert.Equal(5, last.Items.Count);
        Assert.Empty(beyond.Items);
        Assert.Equal(45, beyond.TotalCount);
    }

    private static Task<TestApp> StartPagedAppAsync() =>
        TestApp.StartAsync(
            app => app.MapControllers(),
            configureServices: services => services.AddControllers().AddApplicationPart(typeof(PagedEchoController).Assembly));

    private static async Task<JsonElement> GetPagedAsync(TestApp app, string query)
    {
        using var response = await app.Client.GetAsync($"/test/paged{query}");
        Assert.True(
            response.IsSuccessStatusCode,
            $"Status {(int)response.StatusCode}: {string.Join(" | ", app.Logs.Entries.Where(e => e.Exception is not null).Select(e => e.Exception!.Message))}");
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Request_with_page_size_1000_is_capped_at_100_over_http()
    {
        await using var app = await StartPagedAppAsync();

        var body = await GetPagedAsync(app, "?pageSize=1000");

        Assert.Equal(PagingConstants.MaxPageSize, body.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Missing_and_invalid_query_values_fall_back_to_the_defaults_over_http()
    {
        await using var app = await StartPagedAppAsync();

        var missing = await GetPagedAsync(app, string.Empty);
        var invalid = await GetPagedAsync(app, "?page=-5&pageSize=0");
        var paged = await GetPagedAsync(app, "?page=3&pageSize=50");

        Assert.Equal(1, missing.GetProperty("page").GetInt32());
        Assert.Equal(PagingConstants.DefaultPageSize, missing.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, invalid.GetProperty("page").GetInt32());
        Assert.Equal(PagingConstants.DefaultPageSize, invalid.GetProperty("pageSize").GetInt32());
        Assert.Equal(100, paged.GetProperty("skip").GetInt32());
    }
}
