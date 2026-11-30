class_name BikeEngineAudio
extends BungeeEngineAudio
## The bungee addon's engine audio, with the bike's skid. Bungee plays its skid sound only for a handbrake, wheelspin
## or a locked wheel, never for ordinary braking, so the bike's skid is handed to it as the handbrake. Bungee fades it
## in from a standstill and pitches it up with the speed itself.

## How hard the bike's rear tyre skids, from 0 to 1. Connect the engine sound's SkidChanged here.
func update_skid(amount: float) -> void:
	handbrake = clampf(amount, 0.0, 1.0)
