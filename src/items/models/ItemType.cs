using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Items.Models;

/// <summary>A kind of item that characters and locations can hold, such as gold or a key.</summary>
/// <param name="Id">The id writers reference in scripts.</param>
/// <param name="Name">The name the game displays.</param>
public sealed record ItemType(ItemTypeId Id, string Name) : IIdentifiable<ItemTypeId>;
