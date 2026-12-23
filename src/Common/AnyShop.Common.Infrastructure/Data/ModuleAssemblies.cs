using System.Reflection;

namespace AnyShop.Common.Infrastructure.Data;

/// <summary>Assemblies whose entity configurations make up the database model.</summary>
public sealed record ModuleAssemblies(IReadOnlyList<Assembly> Assemblies);
