// The story the mission verification plays: one mission with a time limit, then the line it must go on with after
// the drive, which reads the mission's outcome, then a conversation back at the garage.
INCLUDE variables.ink
VAR rides = 0
Ready to ride.
+ [MISSION: garage high_garden Test drive time:1000]
    ~ rides = rides + 1
    Made it to High Garden, ride {rides}{mission_deadline_met:, on time|, late}.
    ++ [CONVERSATION: garage Back to the garage]
        Home again.
        -> END
