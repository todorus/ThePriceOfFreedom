// The story's global variables, for stories to include: INCLUDE variables.ink
// It has two parts. First, every variable the game sets: a test checks this part matches the game's, and is the
// same in every story. When a feature sets a new variable, declare it there with a comment that says when the game
// sets it and what it holds. Then, below the marker line, the story's own variables, which only the story sets; each
// story keeps its own there. See src/story/docs/ink-integration.md for how stories use these variables.
//
// Ink can only set a variable the story declares, so every story includes this file, next to functions.ink. The value
// given here is what the story reads until the game first sets it.

// missions

// Whether the courier made the last mission's deadline. The game sets it once a mission's drive is over, before the
// story goes on from the mission's choice: true if the bike arrived within the time limit (MISSION: <start>
// <destination> <description> time:<seconds>), or the mission had none; false if the time ran out.
VAR mission_deadline_met = false

// ---- This story's own variables: set by the story, not the game; each story keeps its own below ----
