using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain.Drafts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application;

internal sealed class ConfigurationReader(PublishedConfiguration published, IReadDb db) : IConfigurationReader
{
    public async Task<IReadOnlyDictionary<string, JsonObject>> GetItemsAsync(string section, CancellationToken ct) => (await published.GetAsync(ct)).Items(section);

    public async Task<IReadOnlyDictionary<string, JsonObject>?> GetDraftItemsAsync(Guid draftId, string section, CancellationToken ct) =>
        await db.Query<Draft>().SingleOrDefaultAsync(d => d.Id == draftId && d.Status == DraftStatus.Open, ct) is { } draft
            ? (await published.GetAsync(ct)).With(draft.Changes).Items(section)
            : null;
}
