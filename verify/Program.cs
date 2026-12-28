using System.Reflection;
using System.Runtime.Loader;
using BrutalityLimbCompat;
using HarmonyLib;

AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    foreach (var directory in args)
    {
        var file = Path.Combine(directory, name.Name + ".dll");
        if (File.Exists(file))
            return AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
    }
    return null;
};
Verify(args[1]);

static void Verify(string brutalityDirectory)
{
    var original = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(brutalityDirectory, "Brutality.dll"));
    var harmony = new Harmony("brutality_limb_compat.verify");
    LimbCompatMod.Install(harmony, original);
    var fragments = original.GetType("Meitou.Brutality.StockLimbFragments", throwOnError: true)!;
    foreach (var name in new[] { "Draw", "Prepare" })
    {
        var method = AccessTools.DeclaredMethod(fragments, name);
        var before = PatchProcessor.GetOriginalInstructions(method);
        var after = PatchProcessor.GetCurrentInstructions(method);
        Check(Harmony.GetPatchInfo(method).Transpilers.Single().owner == harmony.Id, $"Missing hook for {name}.");
        Check(before.Count == after.Count, $"{name} changed instruction count.");
        var changes = before.Zip(after).Where(pair =>
            pair.First.opcode != pair.Second.opcode ||
            (pair.First.operand is MethodBase || pair.Second.operand is MethodBase) &&
            !Equals(pair.First.operand, pair.Second.operand)).ToArray();
        Check(changes.Length == 1 && changes[0].First.operand is MethodInfo { Name: "set_Item" }
            && changes[0].Second.operand is MethodInfo { Name: "KeepOriginal" }, $"Unexpected rewrite in {name}.");

        int storeIndex = before.IndexOf(changes[0].First);
        var missingStore = PatchProcessor.GetOriginalInstructions(method);
        missingStore.RemoveAt(storeIndex);
        CheckUnexpectedBody(method, missingStore, "found 0");
        var changedAppearance = PatchProcessor.GetOriginalInstructions(method);
        changedAppearance[storeIndex - 2].operand = null;
        CheckUnexpectedBody(method, changedAppearance, "Could not verify the character appearance write");

        var replacement = ((MethodInfo)changes[0].Second.operand).GetGenericMethodDefinition().MakeGenericMethod(typeof(string));
        var list = new List<string> { "native stump" };
        replacement.Invoke(null, [list, 0, "generated stump"]);
        Check(list.SequenceEqual(["native stump"]), $"Native list changed in {name}.");
        harmony.Unpatch(method, HarmonyPatchType.Transpiler, harmony.Id);
        Check(Harmony.GetPatchInfo(method)?.Owners.Contains(harmony.Id) != true, $"Unpatch failed for {name}.");
        Console.WriteLine($"{name}: replaced exactly one indexed character write on the installed Brutality assembly.");
    }
}

static void CheckUnexpectedBody(MethodInfo method, List<CodeInstruction> instructions, string expectedError)
{
    try { _ = LimbCompatMod.KeepNativeBody(instructions, method); }
    catch (InvalidOperationException error) when (error.Message.Contains(expectedError, StringComparison.Ordinal)) { return; }
    throw new InvalidOperationException($"Expected the modified {method.Name} instructions to be rejected.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
