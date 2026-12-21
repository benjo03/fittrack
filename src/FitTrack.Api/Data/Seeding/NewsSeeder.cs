using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

public static class NewsSeeder
{
    // Adds the sample news whose title is missing. Without the author account nothing is added.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        var author = await context.Users.SingleOrDefaultAsync(user => user.Username == SeedNews.AuthorUsername, cancellationToken);
        if (author is null)
        {
            return;
        }

        var titles = SeedNews.All.Select(item => item.Title).ToList();
        var existing = await context.News
            .Where(news => titles.Contains(news.Title))
            .Select(news => news.Title)
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;

        foreach (var item in SeedNews.All.Where(item => !existing.Contains(item.Title)))
        {
            context.News.Add(new News
            {
                Title = item.Title,
                Content = item.Content,
                ImagePath = item.ImagePath,
                PublishedAt = now.AddDays(-item.DaysAgo),
                CreatedBy = author,
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
