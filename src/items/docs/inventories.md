# Items and inventories

Every character and every location has an **inventory**: a list of **quantities**, each an amount of one
**item type**. Item types have an **id** that writers use in scripts and a **name** that the game displays, just
like time slots, locations and characters.

## Resources

| Resource | Holds | Feature |
| --- | --- | --- |
| `ItemTypeResource` | `Id`, `Name` of one item type | `src/items/` |
| `QuantityResource` | `Item` (an `ItemTypeResource`) and `Amount` | `src/items/` |
| `CharacterResource` | `Inventory`: the character's starting quantities | `src/characters/` |
| `LocationResource` | `Inventory`: the location's starting quantities | `src/locations/` |
| `GameWorldResource` | `ItemTypes`: every item type of the game | `src/world/` |

## Setting up items

1. Create an `ItemTypeResource` for each kind of item, and replace its GUID id with a short id writers can type,
   for example `gold` / "Gold Coin" or `cellar_key` / "Cellar Key". An id must be unique among the item types.
2. Add every item type to the `GameWorldResource`'s `ItemTypes`.
3. To give a character or location starting items, open its `Inventory` category and add an entry. Choose
   **New QuantityResource**, drop the item type's `.tres` into `Item` and set `Amount`.

Inventories start empty. When you author one:

- **Repeated entries add up.** Two entries of 2 and 3 gold start the character with 5 gold.
- **Zero amounts are skipped**, and an amount can never be negative.
- **An entry without an item type is skipped**, and you get a warning.

## Warnings

These join the world's other warnings (see [schedules.md](../../world/docs/schedules.md#warnings)). They show
on a `WorldValidatorNode` in the editor and as debugger warnings at runtime. None of them stop the game.

| Warning | Meaning |
| --- | --- |
| `DuplicateId` | Two item types share an id. Only the first is used. |
| `UnknownItemType` | An inventory holds an item type that isn't in the world's `ItemTypes`. The amount still counts. |
| `UnassignedInventoryEntry` | An inventory entry has no item type, so it is skipped. |
| `AmbiguousInventoryHolder` | A character and a location share an id. Stories name holders by id, so they cannot use either inventory. |

The `WorldValidatorNode` also watches every item type and inventory entry, so editing an amount or swapping an
item updates the warnings right away. No new scene hookup is needed.

## For writers and code

`Inventory` (`src/items/models/`) is immutable: every change returns a new inventory, and the owner swaps it in
with `character with { Inventory = … }`.

- `AmountOf(item)`: how many are held, or 0.
- `Has(item)`: whether at least one is held.
- `Set(item, amount)`: hold exactly this many. Setting 0 removes the item type.
- `Add(item, amount)`: add to what is held.
- `Remove(item, amount)`: take away. **Removing more than is held leaves 0** instead of failing.

A negative amount throws. `Quantities` lists what is held, at most one quantity per item type and never a zero
amount, in the order the item types were first added.

`GameWorld.Get<ItemType>(id)` looks up an item type's display `Name`. An unknown id throws
`UnknownWorldIdException`. `ItemWorldExtensions.UnknownItemTypes` checks any inventory against the world's item
types; a feature whose models hold an inventory calls it from its own validation.

Characters and locations implement `IInventoryHolder`, so the items feature reaches any inventory by the holder's
id without knowing which feature holds it: `InventoryOf(holderId)` reads it, and
`WorldTransaction.ChangeInventory(holderId, change)` replaces it within a transaction. A new type with an inventory
implements `IInventoryHolder` and needs nothing else. Stories use inventories through `item_amount`, `has_item`,
`item_name`, `give_item`, `take_item` and `move_item` (see [functions.ink](../../../content/stories/story/functions.ink)).
