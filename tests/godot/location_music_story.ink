// The story the location music verification plays on the city map, through the main scene. Every scene starts its
// location's track: the Garage, then Kinashi Tower after a drive, then High Garden after a conversation; then
// #bgm_stop, and an id no track has.
INCLUDE variables.ink
#bgm_garage
The garage hums.
+ [MISSION: garage kinashi_tower Ride to the tower time:100]
-
#bgm_kinashi_tower
The tower looms.
+ [CONVERSATION: high_garden Walk to the garden]
-
#bgm_high_garden
The garden rustles.
#bgm_stop
Silence.
#bgm_nowhere
Still silence.
-> END
