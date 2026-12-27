using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;
using Meitou.Modding;

namespace BrutalityLimbCompat;

public sealed class LimbCompatMod : IMod
{
    internal const string BrutalityId = "dxseba.brutality.stock";
    internal const string BrutalityHash = "EBE4636479AA8456EDBAA9DC13294784272EADB18BFD90C62978C7C9B4B54AAD";
    internal const string ClientHash = "C86AA63D7366606CD55073ACA0134F456F498C2FB40CDF7C9D4A0542941F718F";

    public void Initialize(ModContext context)
    {
        try
        {
            var brutality = context.Dependency<IMod>(BrutalityId)?.GetType().Assembly;
            if (brutality is null || !Matches(brutality, BrutalityHash) || !Matches(typeof(ModContext).Assembly, ClientHash))
            {
                context.Log("Brutality limb compatibility add-on inactive. Requires the tested Brutality 24.1.3 and Meitou 0.53.0 builds.");
                return;
            }

            Install(context.Harmony, brutality);
            context.Log("Brutality limb compatibility enabled. Characters with severed limbs use native body and gear meshes.");
        }
        catch (Exception error)
        {
            context.Log($"Brutality limb compatibility add-on inactive. {error.GetBaseException().Message}");
        }
    }

    internal static bool Matches(Assembly assembly, string expected)
    {
        using var stream = File.OpenRead(assembly.Location);
        return Convert.ToHexString(SHA256.HashData(stream)) == expected;
    }

    internal static void Install(Harmony harmony, Assembly brutality)
    {
        var type = brutality.GetType("Meitou.Brutality.StockLimbFragments", throwOnError: true)!;
        var targets = new[] { "Draw", "Prepare" }.Select(name => AccessTools.DeclaredMethod(type, name)
            ?? throw new MissingMethodException(type.FullName, name)).ToArray();
        foreach (var target in targets)
        {
            if (Harmony.GetPatchInfo(target)?.Transpilers.Count > 0)
                throw new InvalidOperationException($"Another add-on already rewrites {target.Name}.");
            _ = KeepNativeBody(PatchProcessor.GetOriginalInstructions(target), target);
        }

        var hook = new HarmonyMethod(typeof(LimbCompatMod), nameof(KeepNativeBody));
        try
        {
            foreach (var target in targets)
                harmony.Patch(target, transpiler: hook);
        }
        catch
        {
            foreach (var target in targets)
                harmony.Unpatch(target, HarmonyPatchType.Transpiler, harmony.Id);
            throw;
        }
    }

    internal static IEnumerable<CodeInstruction> KeepNativeBody(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var body = instructions.ToList();
        var drawList = original.GetParameters().Single(parameter => parameter.ParameterType.Name == "CharacterDrawList").ParameterType;
        var itemsType = AccessTools.Field(drawList, "Items")?.FieldType ?? AccessTools.Property(drawList, "Items")?.PropertyType;
        // In each supported method, this is the sole indexed draw-list write. Staging and detached pieces use Add.
        var stores = body.Where(i => i.opcode == OpCodes.Callvirt && i.operand is MethodInfo setter &&
            setter.Name == "set_Item" && setter.DeclaringType is { IsGenericType: true } list &&
            list == itemsType && list.GetGenericTypeDefinition() == typeof(List<>)).ToArray();
        if (stores.Length != 1)
            throw new InvalidOperationException($"Expected one character draw-list write in {original.Name}, found {stores.Length}.");

        var store = stores[0];
        var setterMethod = (MethodInfo)store.operand;
        var ignoreStore = AccessTools.DeclaredMethod(typeof(LimbCompatMod), nameof(KeepOriginal))
            .MakeGenericMethod(setterMethod.DeclaringType!.GenericTypeArguments[0]);
        store.opcode = OpCodes.Call;
        store.operand = ignoreStore;
        return body;
    }

    internal static void KeepOriginal<T>(List<T> items, int index, T replacement) { }
}
