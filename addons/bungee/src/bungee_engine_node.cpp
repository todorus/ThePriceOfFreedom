#include "bungee_engine_node.h"

#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/core/error_macros.hpp>
#include <godot_cpp/variant/utility_functions.hpp>

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>

using namespace godot;

namespace {
// Bungee supports pitch shifts of up to two octaves either way.
constexpr double MIN_PITCH = 0.25;
constexpr double MAX_PITCH = 4.0;
constexpr int MIN_OUTPUT_RATE = 8000;
constexpr int MAX_OUTPUT_RATE = 192000;
// A grain right after a reset may produce no output; give up after this many empty grains
// in one render call rather than spinning forever.
constexpr int MAX_EMPTY_GRAINS = 64;
} // namespace

void BungeeEngineNode::_bind_methods() {
	ClassDB::bind_method(D_METHOD("load_sound", "stream", "output_sample_rate"), &BungeeEngineNode::load_sound);
	ClassDB::bind_method(D_METHOD("render_audio_frames", "frame_count"), &BungeeEngineNode::render_audio_frames);
	ClassDB::bind_method(D_METHOD("set_playback_position", "seconds"), &BungeeEngineNode::set_playback_position);
	ClassDB::bind_method(D_METHOD("get_playback_position"), &BungeeEngineNode::get_playback_position);
	ClassDB::bind_method(D_METHOD("set_pitch", "pitch"), &BungeeEngineNode::set_pitch);
	ClassDB::bind_method(D_METHOD("get_pitch"), &BungeeEngineNode::get_pitch);
	ClassDB::bind_method(D_METHOD("set_speed", "speed"), &BungeeEngineNode::set_speed);
	ClassDB::bind_method(D_METHOD("get_speed"), &BungeeEngineNode::get_speed);
	ClassDB::bind_method(D_METHOD("get_backend_name"), &BungeeEngineNode::get_backend_name);

	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "pitch"), "set_pitch", "get_pitch");
	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "speed"), "set_speed", "get_speed");
}

void BungeeEngineNode::load_sound(const Ref<AudioStreamWAV> &p_stream, int p_output_sample_rate) {
	stretcher.reset();
	input.clear();
	pending.clear();
	pending_position.clear();
	pending_read = 0;
	frame_count = 0;

	ERR_FAIL_COND_MSG(p_stream.is_null(), "Bungee: load_sound needs an AudioStreamWAV.");
	ERR_FAIL_COND_MSG(p_output_sample_rate < MIN_OUTPUT_RATE || p_output_sample_rate > MAX_OUTPUT_RATE,
			"Bungee: output sample rate must be 8000..192000 Hz.");
	if (!decode(p_stream)) {
		return;
	}

	stretcher = std::make_unique<Stretcher>(Bungee::SampleRates{ input_sample_rate, p_output_sample_rate }, channel_count);

	// Pad the recording with silence on both sides, wide enough for any grain centred
	// within it, and lay the channels out planar as Bungee reads them.
	padding = stretcher->maxInputFrameCount() + 1;
	channel_stride = intptr_t(frame_count) + 2 * intptr_t(padding);
	std::vector<float> planar(size_t(channel_stride) * size_t(channel_count), 0.0f);
	for (int c = 0; c < channel_count; ++c) {
		float *destination = planar.data() + size_t(c) * size_t(channel_stride) + size_t(padding);
		for (int f = 0; f < frame_count; ++f) {
			destination[f] = input[size_t(f) * size_t(channel_count) + size_t(c)];
		}
	}
	input = std::move(planar);

	restart_at(0.0);
}

bool BungeeEngineNode::decode(const Ref<AudioStreamWAV> &p_stream) {
	const AudioStreamWAV::Format format = p_stream->get_format();
	ERR_FAIL_COND_V_MSG(format != AudioStreamWAV::FORMAT_8_BITS && format != AudioStreamWAV::FORMAT_16_BITS, false,
			"Bungee: use uncompressed 8/16-bit PCM WAV (disable import compression).");

	input_sample_rate = p_stream->get_mix_rate();
	ERR_FAIL_COND_V_MSG(input_sample_rate <= 0, false, "Bungee: the WAV has no sample rate.");
	channel_count = p_stream->is_stereo() ? 2 : 1;

	const PackedByteArray data = p_stream->get_data();
	const uint8_t *bytes = data.ptr();
	const int bytes_per_sample = format == AudioStreamWAV::FORMAT_16_BITS ? 2 : 1;
	frame_count = int(data.size() / (bytes_per_sample * channel_count));
	ERR_FAIL_COND_V_MSG(frame_count <= 0, false, "Bungee: the WAV holds no audio.");

	// Interleaved for now; load_sound lays it out planar once the padding is known.
	const size_t sample_count = size_t(frame_count) * size_t(channel_count);
	input.resize(sample_count);
	if (format == AudioStreamWAV::FORMAT_16_BITS) {
		for (size_t i = 0; i < sample_count; ++i) {
			int16_t sample;
			std::memcpy(&sample, bytes + 2 * i, sizeof(sample)); // little-endian, as Godot stores it
			input[i] = float(sample) / 32768.0f;
		}
	} else {
		for (size_t i = 0; i < sample_count; ++i) {
			input[i] = float(int8_t(bytes[i])) / 128.0f; // Godot stores 8-bit PCM signed
		}
	}
	return true;
}

double BungeeEngineNode::clamp_frame(double p_frame) const {
	if (std::isnan(p_frame)) {
		return 0.0;
	}
	return std::clamp(p_frame, 0.0, double(frame_count));
}

void BungeeEngineNode::restart_at(double p_frame) {
	pending.clear();
	pending_position.clear();
	pending_read = 0;
	played_frame = clamp_frame(p_frame);
	if (!stretcher) {
		return;
	}
	request = Bungee::Request{};
	request.position = played_frame;
	apply_speed_and_pitch();
	request.resampleMode = resampleMode_autoOut;
	stretcher->preroll(request);
}

void BungeeEngineNode::apply_speed_and_pitch() {
	request.pitch = std::clamp(double(pitch), MIN_PITCH, MAX_PITCH);
	// Bungee itself keeps the cursor speed independent of pitch. The engine audio script
	// was tuned against the addon's original prebuilt Windows library, where the cursor moves at
	// speed * pitch, and compensates for that (see the limiter cut in
	// bungee_engine_audio.gd), so this library behaves the same way.
	request.speed = double(speed) * request.pitch;
}

bool BungeeEngineNode::synthesise_grain() {
	apply_speed_and_pitch();

	const Bungee::InputChunk chunk = stretcher->specifyGrain(request, 0.0);
	const int length = chunk.end - chunk.begin;
	ERR_FAIL_COND_V_MSG(chunk.begin < -padding || chunk.end > frame_count + padding || length < 0, false,
			"Bungee: grain input lies outside the padded recording.");

	const int mute_head = std::min(std::max(0, -chunk.begin), length);
	const int mute_tail = std::min(std::max(0, chunk.end - frame_count), length - mute_head);
	stretcher->analyseGrain(input.data() + padding + chunk.begin, channel_stride, mute_head, mute_tail);

	Bungee::OutputChunk output{};
	stretcher->synthesiseGrain(output);

	if (output.frameCount > 0 && output.data != nullptr) {
		const double begin_position = output.request[0] && !std::isnan(output.request[0]->position)
				? output.request[0]->position
				: request.position;
		const double end_position = output.request[1] && !std::isnan(output.request[1]->position)
				? output.request[1]->position
				: begin_position;
		const float *left = output.data;
		const float *right = channel_count > 1 ? output.data + output.channelStride : output.data;
		for (int i = 0; i < output.frameCount; ++i) {
			pending.emplace_back(left[i], right[i]);
			const double t = double(i + 1) / double(output.frameCount);
			pending_position.push_back(clamp_frame(begin_position + (end_position - begin_position) * t));
		}
	}

	stretcher->next(request);
	// The cursor stops at either end of the recording instead of running into silence.
	request.position = clamp_frame(request.position);
	return output.frameCount > 0;
}

PackedVector2Array BungeeEngineNode::render_audio_frames(int p_frame_count) {
	PackedVector2Array result;
	if (p_frame_count <= 0) {
		return result;
	}
	result.resize(p_frame_count); // zero-filled: silence if nothing is loaded
	if (!stretcher) {
		return result;
	}

	int empty_grains = 0;
	while (pending.size() - pending_read < size_t(p_frame_count) && empty_grains < MAX_EMPTY_GRAINS) {
		empty_grains = synthesise_grain() ? 0 : empty_grains + 1;
	}

	const size_t available = std::min(pending.size() - pending_read, size_t(p_frame_count));
	Vector2 *destination = result.ptrw();
	for (size_t i = 0; i < available; ++i) {
		destination[i] = pending[pending_read + i];
	}
	if (available > 0) {
		played_frame = pending_position[pending_read + available - 1];
	}
	pending_read += available;

	// Drop what has been handed out once it outweighs what is still queued.
	if (pending_read > 0 && pending_read >= pending.size() - pending_read) {
		pending.erase(pending.begin(), pending.begin() + std::ptrdiff_t(pending_read));
		pending_position.erase(pending_position.begin(), pending_position.begin() + std::ptrdiff_t(pending_read));
		pending_read = 0;
	}
	return result;
}

void BungeeEngineNode::set_playback_position(double p_seconds) {
	restart_at(input_sample_rate > 0 ? p_seconds * input_sample_rate : 0.0);
}

double BungeeEngineNode::get_playback_position() const {
	return input_sample_rate > 0 ? played_frame / input_sample_rate : 0.0;
}

void BungeeEngineNode::set_pitch(float p_pitch) {
	pitch = p_pitch;
}

float BungeeEngineNode::get_pitch() const {
	return pitch;
}

void BungeeEngineNode::set_speed(float p_speed) {
	speed = p_speed;
}

float BungeeEngineNode::get_speed() const {
	return speed;
}

String BungeeEngineNode::get_backend_name() const {
#ifdef _WIN32
	const char *platform = "Windows";
#else
	const char *platform = "Linux";
#endif
	return String("Bungee ") + Stretcher::edition() + " " + Stretcher::version() + " (godot-cpp, " + platform + ")";
}
