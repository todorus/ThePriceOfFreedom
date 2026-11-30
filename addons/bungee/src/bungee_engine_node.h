#pragma once

#include <bungee/Bungee.h>

#include <godot_cpp/classes/audio_stream_wav.hpp>
#include <godot_cpp/classes/node.hpp>
#include <godot_cpp/variant/packed_vector2_array.hpp>

#include <memory>
#include <vector>

namespace godot {

// One Bungee granular stretcher playing one WAV recording.
//
// The engine audio script drives a cursor through the recording: `speed` is how many
// seconds of the recording pass per second of output (negative plays backwards), and
// `pitch` is a frequency multiplier. As in the addon's original prebuilt Windows library,
// which the script was tuned against, the cursor moves at speed * pitch per output second;
// the script compensates for that itself.
//
// Mirrors the interface of that original library, which this class replaces on every platform:
//   load_sound(AudioStreamWAV, output_sample_rate)
//   render_audio_frames(frame_count) -> PackedVector2Array (stereo, at the output rate)
//   set_playback_position(seconds) / get_playback_position() -> seconds
//   pitch, speed
class BungeeEngineNode : public Node {
	GDCLASS(BungeeEngineNode, Node)

public:
	BungeeEngineNode() = default;
	~BungeeEngineNode() override = default;

	void load_sound(const Ref<AudioStreamWAV> &p_stream, int p_output_sample_rate);
	PackedVector2Array render_audio_frames(int p_frame_count);

	void set_playback_position(double p_seconds);
	double get_playback_position() const;

	void set_pitch(float p_pitch);
	float get_pitch() const;

	void set_speed(float p_speed);
	float get_speed() const;

	String get_backend_name() const;

protected:
	static void _bind_methods();

private:
	using Stretcher = Bungee::Stretcher<Bungee::Basic>;

	bool decode(const Ref<AudioStreamWAV> &p_stream);
	void restart_at(double p_frame);
	void apply_speed_and_pitch();
	bool synthesise_grain();
	double clamp_frame(double p_frame) const;

	std::unique_ptr<Stretcher> stretcher;
	Bungee::Request request{};

	// Planar input audio with `padding` silent frames before and after the recording, so
	// every grain's input chunk can be read without bounds checks.
	std::vector<float> input;
	int channel_count = 0;
	int frame_count = 0;
	int padding = 0;
	intptr_t channel_stride = 0;
	int input_sample_rate = 0;

	// Synthesised stereo output not yet handed to the caller, with the recording position
	// (in input frames) at the start and end of each queued frame range.
	std::vector<Vector2> pending;
	size_t pending_read = 0;
	std::vector<double> pending_position;

	double played_frame = 0.0;
	float pitch = 1.0f;
	float speed = 0.0f;
};

} // namespace godot
