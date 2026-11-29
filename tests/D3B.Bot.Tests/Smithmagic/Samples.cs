using D3B.Bot.Smithmagic;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>What the strategy's tests build, as the earlier tool's tests built it.</summary>
internal static class Samples
{
    public static RawRune Rune(int templateId, int characteristic, double value, double weight, int typeId = 78)
    {
        return new RawRune(templateId, typeId, characteristic, value, weight);
    }

    public static RuneDefinition Definition(int templateId, int characteristic, RuneTier tier, int bonus, int weightUnits, int? effectId = null)
    {
        return new RuneDefinition(templateId, characteristic, tier, bonus, weightUnits, effectId);
    }

    public static StrategySnapshot Snap((int Characteristic, int Value)[]? currentValues = null, int reliquatUnits = 500, (int Template, int Uid, int Quantity)[]? liveRunes = null, int targetTemplateId = 8253, int targetInstanceId = 1001)
    {
        return new StrategySnapshot
        {
            TargetTemplateId = targetTemplateId,
            TargetInstanceId = targetInstanceId,
            ReliquatUnits = reliquatUnits,
            CurrentValues = [.. (currentValues ?? []).OrderBy(line => line.Characteristic).Select(line => new LineValue(line.Characteristic, line.Value))],
            LiveRunes = [.. (liveRunes ?? []).OrderBy(rune => rune.Template).ThenBy(rune => rune.Uid).Select(rune => new LiveRune(rune.Template, rune.Uid, rune.Quantity))],
        };
    }

    /// <summary>A stack of each rune of a catalog's items, its uid the item's plus 100, ten of each.</summary>
    public static (int, int, int)[] Stacks(params int[] templates)
    {
        return [.. templates.Select(template => (template, template + 100, 10))];
    }

    public static ForgeTarget Target(int templateId, double reliquat, params ForgeEffect[] effects)
    {
        return new ForgeTarget(new ForgeItem { TemplateId = templateId, InstanceId = 1001, Effects = [.. effects] }, reliquat);
    }

    public static ForgeItem Stack(int templateId, int uid, int quantity)
    {
        return new ForgeItem { TemplateId = templateId, InstanceId = uid, Quantity = quantity };
    }
}
