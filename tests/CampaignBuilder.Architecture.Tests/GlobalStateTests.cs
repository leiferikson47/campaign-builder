using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit.Sdk;

namespace CampaignBuilder.Architecture.Tests;

public class GlobalStateTests
{
    // Avalonia's XAML compiler adds static fields that are not readonly to GmApp. It gives each one, or a
    // type it sits in, a name starting with "!", which no hand-written C# name can have, so the "!" rule in
    // GlobalStateCheck.IsSkipped skips them. Found on 2026-12-02 (task 04):
    //   CampaignBuilder.GmApp.App.!XamlIlPopulateOverride (private Action<object>)
    //   CampaignBuilder.GmApp.MainWindow.!XamlIlPopulateOverride (private Action<object>)
    //   CompiledAvaloniaXaml.!AvaloniaResources+NamespaceInfo:/App.axaml.Singleton (sits inside !AvaloniaResources)
    //   CompiledAvaloniaXaml.!AvaloniaResources+NamespaceInfo:/MainWindow.axaml.Singleton (the same)
    // Each new .axaml file adds more of the same kind, and they are skipped the same way.
    [Fact]
    public void CoreAndGmAppHoldNoGlobalMutableState()
    {
        string exemptionsPath = Path.Combine(
            FindRepoRoot(), "tests", "CampaignBuilder.Architecture.Tests", "global-state-exemptions.txt");
        Assert.True(File.Exists(exemptionsPath), $"Exemptions file not found at '{exemptionsPath}', so nothing could be checked.");

        // Core has no types yet, so it is loaded by name through the project reference, and may be empty for now.
        // GmApp must have at least one inspected type, so a broken assembly load can't pass silently.
        Type[] coreTypes = Assembly.Load("CampaignBuilder.Core").GetTypes();
        Type[] gmAppTypes = typeof(CampaignBuilder.GmApp.App).Assembly.GetTypes();
        RequireInspectedTypes(gmAppTypes, "CampaignBuilder.GmApp");
        IReadOnlyList<string> problems = GlobalStateCheck.FindProblems(
            [.. coreTypes, .. gmAppTypes], File.ReadAllLines(exemptionsPath));

        Assert.True(problems.Count == 0, "Global mutable state found (design doc 1.5):\n" + string.Join("\n", problems));
    }

    [Fact]
    public void FlagsAMutableStaticField() =>
        Assert.Equal(
            $"{typeof(PlantedMutableField).FullName}.Counter: static field is not readonly",
            Assert.Single(GlobalStateCheck.FindProblems([typeof(PlantedMutableField)], [])));

    [Fact]
    public void FlagsAReadonlyStaticFieldOfAMutableType() =>
        Assert.StartsWith(
            $"{typeof(PlantedMutableType).FullName}.Items: static readonly field of type",
            Assert.Single(GlobalStateCheck.FindProblems([typeof(PlantedMutableType)], [])));

    [Fact]
    public void FlagsAStaticPropertyWithASetter() =>
        Assert.Equal(
            $"{typeof(PlantedSetter).FullName}.Level: static property has a setter",
            Assert.Single(GlobalStateCheck.FindProblems([typeof(PlantedSetter)], [])));

    [Fact]
    public void FlagsAHandWrittenFieldMarkedCompilerGenerated() =>
        Assert.Equal(
            $"{typeof(PlantedMarkedCompilerGenerated).FullName}.Counter: static field is not readonly",
            Assert.Single(GlobalStateCheck.FindProblems([typeof(PlantedMarkedCompilerGenerated)], [])));

    [Fact]
    public void FailsWhenNoTypeOfAnAssemblyIsInspected()
    {
        Assert.Throws<TrueException>(() => RequireInspectedTypes([], "Example.Assembly"));
        Assert.Throws<TrueException>(() => RequireInspectedTypes(
            typeof(PlantedImmutable).GetNestedTypes(BindingFlags.NonPublic), "Example.Assembly")); // only the compiler-made <>c type
        RequireInspectedTypes([typeof(PlantedImmutable)], "Example.Assembly"); // one hand-written type: no failure
    }

    [Fact]
    public void AllowsImmutableStaticMembersAndSkipsCompilerGeneratedOnes()
    {
        Type[] types = [typeof(PlantedImmutable), .. typeof(PlantedImmutable).GetNestedTypes(BindingFlags.NonPublic)];
        Assert.Contains(types, type => type.Name.StartsWith('<')); // the lambda's compiler-made cache class is really there
        Assert.Empty(GlobalStateCheck.FindProblems(types, []));
    }

    [Fact]
    public void AllowsAnExemptedMember() =>
        Assert.Empty(GlobalStateCheck.FindProblems(
            [typeof(PlantedMutableField)],
            ["# a comment", "", $"{typeof(PlantedMutableField).FullName}.Counter: planted for this test"]));

    [Fact]
    public void FlagsAStaleExemption() =>
        Assert.Contains(
            "CampaignBuilder.Nowhere.Thing.Member: exemption matches no offending member",
            Assert.Single(GlobalStateCheck.FindProblems([typeof(PlantedImmutable)], ["CampaignBuilder.Nowhere.Thing.Member: left behind"])));

    [Theory]
    [InlineData("no colon here")]
    [InlineData("NoDot: a reason")]
    [InlineData("Some.Type.Member: ")]
    public void FlagsAMalformedExemptionLine(string line) =>
        Assert.Contains(
            "line 1 is not \"Namespace.Type.Member: reason\"",
            Assert.Single(GlobalStateCheck.FindProblems([], [line])));

    private static void RequireInspectedTypes(IReadOnlyCollection<Type> types, string assemblyName) =>
        Assert.True(
            types.Count(type => !GlobalStateCheck.IsSkipped(type)) > 0,
            $"The global-state test inspected no types in {assemblyName}, so nothing was checked; the assembly may not have loaded.");

    // Walks up from the test's output folder to the folder holding global.json (the repo root).
    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No global.json found above '{AppContext.BaseDirectory}'; cannot locate the repo root.");
    }

    // Planted types: each holds exactly the kind of member its test is about.
    private static class PlantedMutableField
    {
        internal static int Counter = 1;
    }

    private static class PlantedMutableType
    {
        internal static readonly List<int> Items = [];
    }

    private static class PlantedSetter
    {
        internal static int Level { get; set; } = 1;
    }

    // Hand-written, but marked as if a compiler made it: the attribute must not hide it.
    private static class PlantedMarkedCompilerGenerated
    {
        [CompilerGenerated]
        internal static int Counter = 1;
    }

    private static class PlantedImmutable
    {
        internal const int Limit = 3;
        internal static readonly string Name = "name";
        internal static readonly decimal Price = 1.5m;
        internal static readonly DayOfWeek Day = DayOfWeek.Monday;
        internal static readonly Guid Id = Guid.Empty;
        internal static readonly TimeSpan Wait = TimeSpan.FromSeconds(1);

        internal static int Answer { get; } = 42;

        internal static Func<int> Make() => () => Limit;
    }
}
