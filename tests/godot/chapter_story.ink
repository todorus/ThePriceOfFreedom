// The story the chapter verification plays: a chapter opens, power moves, the power shift shows it, then a choice
// waits for the screen and the story goes on. Its power variables start the chapter at 0, so the record the game
// makes as the chapter opens shows.
VAR heiress_power = 33
VAR treasurer_power = 33
VAR shepard_power = 33
VAR heiress_power_at_chapter_start = 0
VAR treasurer_power_at_chapter_start = 0
VAR shepard_power_at_chapter_start = 0

CHAPTER 7: The Verification
~ heiress_power += 10
~ treasurer_power -= 5
~ shepard_power -= 5
Power moves.
POWERSHIFT
+ [Carry on]
-
After the shift.
-> END
