using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Storefront.Application.Wishes;

/// <summary>Takes the oldest wish. Asking when there is none costs nothing.</summary>
[Job(AiJob.Design)]
public sealed record TakeWishCommand : ICommand<NextWish>, ITransactionalCommand, ICounted
{
    int ICounted.Records => 0;
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}

/// <param name="Wish">Null if nobody wishes for anything.</param>
public sealed record NextWish(TakenWish? Wish);

/// <param name="Page">The page that the person was looking at.</param>
/// <param name="Earlier">What was asked and answered in this draft before. The oldest comes first.</param>
public sealed record TakenWish(Guid Id, string Text, string Page, IReadOnlyList<EarlierWish> Earlier);

public sealed record EarlierWish(string Text, string? Answer);

/// <summary>The look, the pages and the events as they are in the draft now.</summary>
[Job(AiJob.Design)]
public sealed record GetDesignForWishQuery(Guid WishId) : IQuery<DesignForWish>;

/// <param name="Revision">Send it with every edit.</param>
/// <param name="Look">The address that shows the normal look of the draft. It works for a short time.</param>
/// <param name="EventLooks">The same for each event, as if it were going on.</param>
/// <param name="ProductTypes">The kinds of products of the shop, by their key.</param>
/// <param name="Problems">What has to be fixed before a person can publish it.</param>
public sealed record DesignForWish(
    int Revision, string? Look, IReadOnlyDictionary<string, string> EventLooks, IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonObject>> Design,
    IReadOnlyDictionary<string, string> ProductTypes, IReadOnlyList<string> Problems) : ICounted
{
    int ICounted.Records => Design.Sum(s => s.Value.Count);
}

/// <summary>What the items can contain.</summary>
/// <param name="Blocks">Everything about these kinds of blocks. Without them, a page schema only names the kinds and their fields, because all of it is long.</param>
[Job(AiJob.Design)]
public sealed record GetDesignSchemaQuery(string? Section, IReadOnlyList<string> Blocks) : IQuery<DesignSchemas>;

public sealed record DesignSchemas(IReadOnlyList<DesignSchema> Sections) : ICounted
{
    int ICounted.Records => Sections.Count;
}

public sealed record DesignSchema(string Section, string Description, JsonObject ItemSchema);

[Job(AiJob.Design)]
public sealed record EditDesignCommand(Guid WishId, int Revision, List<ItemEdit>? Edits) : ICommand<EditedDesign>, ITransactionalCommand, ICounted
{
    int ICounted.Records => Edits?.Count ?? 0;
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}

public sealed record EditedDesign(int Revision, IReadOnlyList<string> Problems);

/// <summary>Says no to a wish that is not about the design of the web shop, such as writing a program or homework.</summary>
[Job(AiJob.Design)]
public sealed record DeclineWishCommand(Guid WishId, string? Reason) : ICommand<Guid>, ITransactionalCommand, ICounted
{
    int ICounted.Records => 1;
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}

/// <param name="Answer">One or two sentences for the person.</param>
[Job(AiJob.Design)]
public sealed record FinishWishCommand(Guid WishId, string? Answer) : ICommand<Guid>, ITransactionalCommand, ICounted
{
    int ICounted.Records => 1;
    string ITransactionalCommand.LockKey => IDraftEditor.LockKey;
}

[Job(AiJob.Design)]
public sealed record GetPicturesForDesignQuery(Guid? Before) : IQuery<PicturesForDesign>;

public sealed record PicturesForDesign(IReadOnlyList<PictureForDesign> Pictures) : ICounted
{
    int ICounted.Records => Pictures.Count;
}

/// <param name="Description">What it shows.</param>
public sealed record PictureForDesign(Guid Id, string Description, int Width, int Height);

[Job(AiJob.Design)]
public sealed record AddPictureForDesignCommand(Guid WishId, string? Address, string? Base64, string? Description) : ICommand<PictureForDesign>, ICounted
{
    int ICounted.Records => 1;
}
