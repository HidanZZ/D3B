using D3B.Data;
using D3B.Data.Packs;
using D3B.Data.World;
using D3B.Engine.World;

namespace D3B.Bot.Smithmagic;

/// <summary>Where the smithmagic workshops are, and which skill an item is forged with (D623).</summary>
/// <remarks>
/// <para>
/// Measured on client 3.7.14.18: six skills of <c>SkillsDataRoot</c> have <c>isForgemagus</c> set, each on the item types of
/// its <c>modifiableItemTypeIds</c>: 113 on weapons, 118 on bows, wands and staffs, 164 on belts and boots, 166 on hats
/// and cloaks, 168 on amulets and rings, 351 on shields; the pack keeps them (<see cref="D3B.Data.Jobs.ForgemagusCatalog"/>).
/// </para>
/// <para>
/// The client's hints draw the smithmagic workshops with picture <see cref="HintGfx"/> (« Atelier des forgemages »), on
/// seven maps, each in front of a door that leads into one inside at its coordinates (<see cref="WorldInsides"/>). The
/// captures of 2026-11-29 opened the inside behind map 212601859, 217056262, whose elements offer all six skills. Which
/// element offers which skill, only the server says, once the character stands there.
/// </para>
/// </remarks>
public static class SmithmagicWorkshops
{
    /// <summary>The hints' picture of the smithmagic workshops.</summary>
    public const int HintGfx = 308;

    /// <summary>Gets the smithmagic skill an item is forged with.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="skillId">The skill, when found.</param>
    /// <returns><see langword="null"/> when found, else why not: <see cref="WorkshopEnd.NoTable"/> for a pack written before the table, <see cref="WorkshopEnd.NoSkill"/> for an item no skill works on.</returns>
    public static WorkshopEnd? TryGetSkill(GameTables tables, int itemId, out int skillId)
    {
        ArgumentNullException.ThrowIfNull(tables);

        skillId = 0;

        if (!tables.Items.TryGetItem(itemId, out var item))
            return WorkshopEnd.NoSkill;

        try
        {
            return tables.Forgemagus.TryGetSkill(item.TypeId, out skillId) ? null : WorkshopEnd.NoSkill;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return WorkshopEnd.NoTable;
        }
    }

    /// <summary>Gets the maps of the smithmagic workshops: the inside behind each map a workshop's hint stands on, else that map.</summary>
    /// <param name="tables">The pack's tables, whose hints place the workshops.</param>
    /// <param name="graph">The world graph, whose doors lead into them.</param>
    /// <param name="atlas">The atlas placing each map.</param>
    /// <returns>The maps, none when the pack holds no hints.</returns>
    public static IReadOnlySet<long> Maps(GameTables tables, WorldGraph graph, WorldAtlas atlas)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(atlas);

        try
        {
            var maps = new HashSet<long>();

            foreach (var hint in tables.Hints.Hints.ToArray().Where(hint => hint.Gfx == HintGfx))
            {
                var insides = WorldInsides.Of(graph, atlas, hint.MapId);

                if (insides.Count is 0)
                    maps.Add(hint.MapId);
                else
                    maps.UnionWith(insides);
            }

            return maps;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return new HashSet<long>();
        }
    }
}
