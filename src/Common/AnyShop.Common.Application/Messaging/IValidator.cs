using AnyShop.Common.Domain;

namespace AnyShop.Common.Application.Messaging;

/// <summary>Checks the input of a command or query before its handler runs.</summary>
public interface IValidator<in TRequest>
{
    void Validate(TRequest request, InputChecks checks);
}
