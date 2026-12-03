using System.Runtime.InteropServices;

namespace D3B.Data.Jobs;

/// <summary>An item type a smithmagic skill works on, from the client's <c>SkillsDataRoot</c>: a skill whose <c>isForgemagus</c> is set lists it in <c>modifiableItemTypeIds</c> (D609).</summary>
/// <remarks>Unmanaged and packed, as <see cref="Skill"/>: MemoryPack copies an array of it as raw bytes.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ForgemagusType
{
    /// <summary>Gets the item type, such as amulets.</summary>
    public int ItemTypeId { get; }

    /// <summary>Gets the smithmagic skill that works on it, which a workshop's element offers.</summary>
    public int SkillId { get; }

    /// <summary>Initializes a new instance of the <see cref="ForgemagusType"/> struct.</summary>
    /// <param name="itemTypeId">The item type.</param>
    /// <param name="skillId">The skill.</param>
    public ForgemagusType(int itemTypeId, int skillId)
    {
        ItemTypeId = itemTypeId;
        SkillId = skillId;
    }
}
