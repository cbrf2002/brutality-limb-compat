using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Modding;

namespace BrutalityLimbCompat;

public sealed class LimbCompatMod : IMod
{
    internal const string BrutalityId = "dxseba.brutality.stock";

    public void Initialize(ModContext context)
    {
        try
        {
            var brutality = context.Dependency<IMod>(BrutalityId)?.GetType().Assembly;
            if (brutality is null)
            {
                context.Log("Brutality limb compatibility add-on inactive. Brutality dependency is unavailable.");
                return;
            }

            var fragments = brutality.GetType("Meitou.Brutality.StockLimbFragments", throwOnError: true)!;
            if (AccessTools.DeclaredField(fragments, "installed")?.GetValue(null) is null)
            {
                context.Log("Brutality limb compatibility add-on inactive. Brutality did not initialize its stock limb rendering hooks.");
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
        var instanceType = setterMethod.DeclaringType!.GenericTypeArguments[0];
        int storeIndex = body.IndexOf(store);

        // The write must store the same local CharacterInstance whose Appearance was just set.
        int receiverIndex = storeIndex < 4 ? -1 : body.FindLastIndex(storeIndex - 3,
            Math.Min(4, storeIndex - 2), i => i.opcode == OpCodes.Ldloca_S);
        if (storeIndex < 4 ||
            body[storeIndex - 2].opcode != OpCodes.Call ||
            body[storeIndex - 2].operand is not MethodInfo appearanceSetter ||
            appearanceSetter.Name != "set_Appearance" || appearanceSetter.DeclaringType != instanceType ||
            receiverIndex < 0 ||
            body[storeIndex - 1].opcode != OpCodes.Ldloc_S ||
            body[receiverIndex].operand is not LocalVariableInfo receiver ||
            body[storeIndex - 1].operand is not LocalVariableInfo stored || receiver.LocalIndex != stored.LocalIndex)
            throw new InvalidOperationException($"Could not verify the character appearance write in {original.Name}.");

        var ignoreStore = AccessTools.DeclaredMethod(typeof(LimbCompatMod), nameof(KeepOriginal))
            .MakeGenericMethod(instanceType);
        store.opcode = OpCodes.Call;
        store.operand = ignoreStore;
        return body;
    }

    internal static void KeepOriginal<T>(List<T> items, int index, T replacement) { }
}
