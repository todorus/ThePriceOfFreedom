# Game Design: Interactive Fiction

A cyberpunk game that mixes arcade racing with a visual novel, made for Game Off 2026. The original pitch is the
[team-forming post](https://itch.io/jam/game-off-2026/topic/7310751/forming-a-team-for-a-cyberpunk-arcade-racer-visual-novel)
on itch.io.

## Premise

The player is a **data courier**. Clients hire them to carry valuable data across the city. The player can
deliver the data to the recipient the client named, or take it to someone else. What the player says and does
when they pick up and hand over the data shapes the schemes of the city's elite.

## Inspirations

| Aspect | Inspiration |
| --- | --- |
| Story and tone | _Akira_, _Johnny Mnemonic_ |
| City map | _911 Operator_ |
| Driving | _Speed Demons 2_ |
| Dialogue | _Aether and Iron_ |

## Core loop

1. **Pick a client.** The player picks a conversation with an available client on the city map.
2. **Drive to the client.** The drive is 2.5D arcade highway racing.
3. **Meet the client.** A dialogue scene, in which the player takes on the data.
4. **Pick a recipient.** The player picks a mission on the map, which says where to take the data: the client's
   recipient or someone else.
5. **Drive to the recipient.**
6. **Meet the recipient.** A dialogue scene, in which the player hands over the data.

Then the loop starts again with the next client.

The game has three parts:

- **Map**: the city, showing the locations and what the player can do there: a speech bubble for each conversation,
  and an exclamation mark for each mission (a delivery from one location to another). Picking a conversation takes
  the player there; a mission is driven, and leaves the player at its destination. The game moves the player, never
  the story.
- **Driving**: arcade racing between two locations. The highway splits now and then; a nav display shows the lanes of
  the right fork and how far the split is. The wrong fork is a detour that adds a kilometre to the route, and at its end the road
  splits again, one fork leading back to the route ([detours.md](../src/driving/docs/detours.md)).
- **Meetings**: visual novel scenes with character sprites, written in ink.

## Content

Writing, music and art are made by people. The team uses no generative AI for them. The game needs:

- **Writing**: the meetings, written in ink.
- **Music and sound**: racing music, and ambient sound for the meetings.
- **3D art**: roads and vehicles for the driving.
- **2D art**: character sprites for the meetings.

## Time, locations and characters

The player visits characters at locations: clients and recipients are characters, and pickups and deliveries
happen at locations on the city map. Time is measured in **days**, and every day is divided into the same
ordered **time slots** (for example morning, afternoon and evening). The designer chooses how many slots a day
has and what they are called.

Time moves one slot at a time. After the last slot of a day comes the first slot of the next day. Only stories
move time on, so time is driven by the narrative. Driving takes time too, but the story decides when that time
passes and how much.

Each **character** is at one location, or nowhere. Several characters can be at the same location at once.
Characters do not follow a schedule: stories move them, so where the player finds a client or recipient is
driven by the narrative, just like time. The player character is the exception: the game moves them, to a
conversation they pick on the map, or to a mission's destination once it is driven. A gameplay setting can make characters follow a daily schedule instead (one location per
time slot); a story can then still move a character, for the rest of that time slot.

Time slots, locations and characters each have an **id** that writers use in scripts and a **name** that the game
displays. See [schedules.md](../src/world/docs/schedules.md) for how they are authored.

## Items and inventories

Every character and every location has an **inventory**. An inventory holds **quantities** of **item types**, for
example 5 gold coins and 1 cellar key. Item types have an **id** for scripts and a **name** for display. Amounts
are whole numbers and never negative: taking away more than is there leaves none. The designer chooses the item
types and what each character and location starts with. See
[inventories.md](../src/items/docs/inventories.md).

The data the courier carries is an item. The client gives it to the courier, and the courier gives it to
whoever they deliver it to.

Inventories also track the standing of the city's elite. A quantity on a character, such as **Power**, can go
up or down depending on who received which data.

## Chapters

The story has four chapters: The Cover-Up, The Promise, The Price and The Betrayal. Each opens on a chapter title
screen and returns to the Garage before the next chapter starts. The campaign currently has no power variables or
power-shift screen.
See [chapters.md](../src/chapters/docs/chapters.md) for the chapter screens and optional experimental power support.

## Stories

Writers write the game's scenes as [ink](https://www.inklestudios.com/ink/) stories. A story can read the world,
such as the time, who is where, names and inventories. It can give, take and move items, it can move characters
to other locations, and it can let time pass. What a
story changes stays changed for the rest of the game. See
[functions.ink](../content/stories/story/functions.ink) for the functions writers can call, and
[ink-integration.md](../src/story/docs/ink-integration.md) for how stories use them.

Stories also decide what a race leads to, such as what happens when the courier arrives late.

## Open questions

These are not settled yet:

- Whether to retain the experimental power mechanic.
- How the game ends.
