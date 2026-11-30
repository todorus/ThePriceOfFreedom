# Character portraits and registry

`CharacterResource.Representation` is a `CharacterRepresentationResource`: how the character looks. It holds
the sprites the game shows of them:

| Sprite | Shown |
| --- | --- |
| `Head` | Not shown at the moment: the city map shows the conversations and missions at a location, not who is there ([city-map-game.md](../../roads/docs/city-map-game.md)). |
| `Full` | Standing in the cast of a conversation, while they take part in it (see [dialog-view.md](../../dialog/docs/dialog-view.md#speakers)). |

Each character's resource embeds its representation. For now `Full` is the same neutral head sprite as `Head`;
the artist's full sprites replace it later, one resource at a time. The representation is presentation data and
is not copied to `Character`; nodes read its sprites off the registry's resources. A character's voice clips are
authored the same way, in its **Voice** category (see [barks.md](barks.md)).

`CharacterRegistryResource.GetCharacter(string)` (or the `CharacterId` overload) returns the
original resource, or null for an unregistered id. The registry supplies world membership through
`GameWorldResource.CharacterRegistry` as well as portrait lookup. World initialization converts its entries to
immutable runtime characters. Presentation keeps the original resources for textures; domain models retain
no resources or textures.

Open `res://content/characters/character_registry.tres` in the Inspector and press **Collect character resources** after
adding character resources. The tool recursively collects standalone `.tres` and `.res` character resources
under `res://`, skips hidden directories, checks duplicate ids, replaces the list and saves the registry.
An unsaved or embedded registry must be saved by the designer. Runtime lookup uses the serialized list,
so exported builds do not scan their filesystem. Child authoring resources are already tools.

## Stage order

`CharacterResource.Order` (in the **Appearance** category) is where the character stands in a row of characters,
such as a conversation's cast ([dialog-view.md](../../dialog/docs/dialog-view.md#stage-order)): lower stands further
left, higher further right, and characters with the same order stand in the order they joined. Leave it at 0 for a
character with no fixed side; give a negative order to keep one to the left, a positive one to the right. It is
copied to `Character.Order`. In the dialogue cast, a lone visible character with positive order stands at the right
edge, leaving the left empty; a lone character with zero or negative order stands at the left edge.

## Adding a character

To add a character, configure its resource (including its starting location and representation) and add it to the
shared registry, manually or with the collection button. The next initialized world includes it automatically.
Removing a registry entry removes that character from the next world. No separate world character list needs updating.

The city map no longer shows portraits over the locations: `CharacterPortraitRowNode` and its shader were removed
when the markers began to show conversations and missions instead.

## Verification

Registry integration was verified in headless Godot 4.7.1: world construction includes every registered character at
its start location. Temporary checks covered registry-only additions/removals, null entries, duplicate ids, player
membership, registry replacement and nested validator subscriptions.
