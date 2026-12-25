using AnyShop.Common.Application.Secrets;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.Carriers;

/// <summary>Opens the key of a connected carrier. Nothing else in the application sees it.</summary>
internal sealed class CarrierAccounts(IEnumerable<ICarrier> carriers, ISecretBox secrets)
{
    public IEnumerable<ICarrier> All => carriers;

    public ICarrier? Find(string? provider) => carriers.SingleOrDefault(c => c.Info.Key == provider);

    /// <returns>Null if somebody disconnected it, or if the server has another key now.</returns>
    public CarrierAccount? Open(CarrierLink link) =>
        link is { RemovedAt: null, Environment: { } environment, PickUpId: { } pickUpId } && secrets.Open(CarrierSecrets.PurposeOf(link.Id), link.Secret) is { } token
            ? new CarrierAccount(Enum.Parse<CarrierEnvironment>(environment), token, link.Code, pickUpId)
            : null;
}
