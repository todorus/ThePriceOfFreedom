// The story the map options capture plays: it opens on the map, with two options at Kinashi Tower and one at Bravo Labs.
INCLUDE variables.ink
+ [CONVERSATION: kinashi_tower Talk to Heiress] -> END
+ [MISSION: kinashi_tower power_substation Deliver kill orders time:100] -> END
+ [CONVERSATION: bravo_labs Visit Bravo Labs] -> END
