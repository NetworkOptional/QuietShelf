namespace QuietShelf.Core.Entities;

public sealed class Tag
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public ICollection<PhysicalCopy> Copies { get; set; } = [];
}
