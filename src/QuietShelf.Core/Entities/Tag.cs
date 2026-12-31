namespace QuietShelf.Core.Entities;

/// <summary>
/// Represents a reusable user-defined label attached to physical copies via a many-to-many join table.
/// </summary>
public sealed class Tag
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public ICollection<PhysicalCopy> Copies { get; set; } = [];
}
