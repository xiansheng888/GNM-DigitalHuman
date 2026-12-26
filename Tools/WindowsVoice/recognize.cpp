// CPU-only Windows x64. C# serializes use of a single recognizer for this panel.
#include "whisper.h"
#include <cmath>
#include <cstring>
#include <memory>
#include <string>
#include <vector>

#define EXPORT extern "C" __declspec(dllexport)

struct Recognizer {
    std::string vad_model;
    whisper_context *ctx = nullptr;
    ~Recognizer() { if (ctx) whisper_free(ctx); }
};

EXPORT Recognizer* prism_open(const char *model) noexcept {
    try {
        auto engine = std::make_unique<Recognizer>();
        std::string path(model);
        engine->vad_model = path.substr(0, path.find_last_of("/\\") + 1) + "ggml-silero-v5.1.2.bin";
        auto config = whisper_context_default_params();
        config.use_gpu = false;
        engine->ctx = whisper_init_from_file_with_params(model, config);
        return engine->ctx ? engine.release() : nullptr;
    } catch (...) { return nullptr; }
}

EXPORT void prism_close(Recognizer *engine) { delete engine; }

EXPORT int prism_recognize(Recognizer *engine, const short *pcm, int samples, char *output, int capacity) noexcept {
    if (!engine || !pcm || samples < 4800 || samples > 336000 || !output || capacity < 2) return -1;
    try {
        auto ctx = engine->ctx;
        std::vector<float> input(samples);
        double energy = 0;
        for (int i=0; i<samples; ++i) {
            input[i] = pcm[i] / 32768.0f;
            energy += input[i]*input[i];
        }
        if (std::sqrt(energy/samples)<0.003) return -2;
        auto params = whisper_full_default_params(WHISPER_SAMPLING_GREEDY);
        // Reject non-speech before decoding. Without this, room noise can become a fluent phrase.
        params.vad = true;
        params.vad_model_path = engine->vad_model.c_str();
        params.vad_params = whisper_vad_default_params();
        params.vad_params.threshold = 0.55f;
        params.vad_params.speech_pad_ms = 150;
        params.vad_params.min_silence_duration_ms = 350;
        params.n_threads = 4;
        params.language = "zh";
        params.initial_prompt = "以下是普通话简体中文对话。";
        params.translate = false;
        params.no_context = true;
        params.print_realtime = params.print_progress = params.print_timestamps = false;
        params.suppress_nst = true;
        params.greedy.best_of = 1;
        params.temperature_inc = 0;
        if (whisper_full(ctx, params, input.data(), samples) != 0) return -3;
        std::string result;
        for (int i=0; i<whisper_full_n_segments(ctx); ++i) {
            if (whisper_full_get_segment_no_speech_prob(ctx,i) < .8f)
                result += whisper_full_get_segment_text(ctx, i);
        }
        if (result.size() >= static_cast<size_t>(capacity)) return -3;
        std::memcpy(output,result.data(),result.size());
        return static_cast<int>(result.size());
    } catch (...) { return -3; }
}
