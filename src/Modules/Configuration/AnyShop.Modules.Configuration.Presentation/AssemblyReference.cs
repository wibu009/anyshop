using System.Reflection;

namespace AnyShop.Modules.Configuration.Presentation;

/// <summary>Lets the module find its endpoints.</summary>
public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
