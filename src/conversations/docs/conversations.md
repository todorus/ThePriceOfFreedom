# Conversations

A conversation is a scene the player goes to on the city map. The story offers it at a location. Once the player picks
it, the game moves the player character there, and the story goes on from the conversation's choice.

## For writers

Write the choice as `CONVERSATION: <location_id> <description>`, bracketed so ink does not print it:

```ink
INCLUDE functions.ink
INCLUDE variables.ink

=== garage ===
Two calls are waiting.
+ [CONVERSATION: kinashi_tower Talk to the Heiress] -> heiress
+ [CONVERSATION: high_garden Meet the Treasurer] -> treasurer
```

- It follows the rules of the [Choice formats](../../story/docs/ink-integration.md#choice-formats): the text is
  trimmed, the space after the colon is optional, `CONVERSATION` must be in capitals, and the location must be one the
  world holds.
- **The description is required.** It is the speech bubble's tooltip on the map, and the conversation's line in the
  list beside the map when the player uses the keys or a controller. A conversation takes no arguments.
- Its icon, a speech bubble, stands over its location, beside any other option there. A location can offer several
  conversations and missions at once.
- While it is pointed at, the map draws the journey from where the player is to the location; none when the player is
  there already.
- Conversations and missions may be offered together. Plain choices may not be mixed in.
- **The game moves the player** there before the story goes on. Do not move the player character yourself: the
  story's next line already reads the world with the player there.

## How it works

| Part | Model (`models/`, pure, tested) | Node / event |
| --- | --- | --- |
| The format | `ConversationChoice`, `ConversationChoiceParser`, reading with `ChoiceText` (`story/`) | — |
| The offer on the map | `DialogChoices`, `MapChoiceOption` (`dialog/`), `MapOption` (`locations/`) | `DialogNode`, `MapOptionsOfferedEvent` |
| The pick | `DialogSession.OnMapOptionChosen` gives the option picked | `MapOptionChosenEvent`, `ConversationChosenEvent` |
| The move | `CharacterWorldExtensions.MovePlayer` (`characters/`) | `ConversationNode`, `WorldChangeRequestedEvent` |

```
icon click / ui_accept ── MapOptionChosenEvent(turn, index) ──► DialogNode: a conversation
DialogNode ── ConversationChosenEvent(story, turn, index, conversation) ──► ConversationNode
ConversationNode ── WorldChangeRequestedEvent(id, player at the location) ──► WorldState
WorldState ── WorldStateChangedEvent(id) ──► ConversationNode
ConversationNode ── StoryChoiceSelectedEvent(story, turn, index) ──► StoryNode: reads on, with the player there
```

- **The dialog does not make the choice.** For a conversation, `DialogNode` publishes a `ConversationChosenEvent` in
  place of a `StoryChoiceSelectedEvent`, so the story never reads on before the player has been moved.
- **The choice waits for the move.** `ConversationNode` asks the world's owner to move the player character, and
  makes the choice only on the answer to that request: the `WorldStateChangedEvent` with its id, or a
  `WorldChangeRejectedEvent`, which is logged as an error. Either way the story goes on, so a failed move never leaves
  the player stuck. A world without a player character has no one to move, and the choice is made at once.
- It takes one conversation at a time, and ignores another picked while the player is on the way.

## Hookup

`scenes/city_map.tscn` carries this already: a `Node` named `Conversation` with
`src/conversations/nodes/ConversationNode.cs`, beside `Mission`. It is a bus participant, so it needs no connections.
For another scene that offers conversations, add the same node. The scene also needs a `StoryNode` and a
`DialogNode` that offers options on a map ([dialog-view.md](../../dialog/docs/dialog-view.md#map-options)).

`tests/godot/mission-verification.tscn` picks a conversation through the real main scene after its mission, and
checks the player is taken there (see [tests/godot/README.md](../../../tests/godot/README.md#mission-verification)).
