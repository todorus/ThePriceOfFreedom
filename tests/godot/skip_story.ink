// The story the skip verification plays: long lines, a plain choice whose second branch the skip must never take,
// more lines, then a mission from the garage, and the line it goes on with after the drive.
INCLUDE variables.ink
The rain had not stopped for three days. Neon bled across the wet asphalt, and somewhere below the overpass a siren wound up and died again.
You checked the package under your jacket: still dry, still sealed, still heavy with whatever it was nobody wanted you to know.
The garage door rattled open, and the smell of oil and ozone rolled out to meet you.
* [Step inside]
    You step inside, out of the rain.
* [Walk away]
    You walk away. The skip never reads this line.
- Kimi looks up from the bike and nods at the package.
"High Garden. Before the shift changes, or the buyer walks."
+ [MISSION: garage high_garden Take the package time:1000]
    Made it to High Garden{mission_deadline_met:, on time|, late}.
    -> END
