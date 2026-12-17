// The dispatcher owns the engine and the immutable PCM buffers. XAudio2 only
// reads the samples. Its processing thread never calls managed code.
#include <windows.h>
#include <xaudio2.h>
#include <array>
#include <atomic>
#include <vector>
#include <new>

namespace {
constexpr int count = 8, slots = 12;
struct Meter final : IXAudio2VoiceCallback {
    std::atomic<unsigned> starts{0};
    void STDMETHODCALLTYPE OnBufferStart(void*) override { starts.fetch_add(1, std::memory_order_relaxed); }
    void STDMETHODCALLTYPE OnVoiceProcessingPassStart(UINT32) override {}
    void STDMETHODCALLTYPE OnVoiceProcessingPassEnd() override {}
    void STDMETHODCALLTYPE OnStreamEnd() override {}
    void STDMETHODCALLTYPE OnBufferEnd(void*) override {}
    void STDMETHODCALLTYPE OnLoopEnd(void*) override {}
    void STDMETHODCALLTYPE OnVoiceError(void*, HRESULT) override {}
};
struct Bus {
    IXAudio2* engine = nullptr;
    IXAudio2MasteringVoice* master = nullptr;
    std::array<IXAudio2SourceVoice*, slots> voices{};
    std::array<std::vector<BYTE>, count> samples;
    Meter meter;
    unsigned hover = 0, action = 0;
    bool init(bool silent) {
        if (FAILED(XAudio2Create(&engine, 0, XAUDIO2_USE_DEFAULT_PROCESSOR))) return false;
        if (FAILED(engine->CreateMasteringVoice(&master))) return false;
        if (silent && FAILED(master->SetVolume(0))) return false;
        WAVEFORMATEX format{WAVE_FORMAT_PCM, 1, 44100, 88200, 2, 16, 0};
        for (auto& voice : voices) {
            if (FAILED(engine->CreateSourceVoice(&voice, &format, XAUDIO2_VOICE_NOPITCH, 1.f,
                                              silent ? &meter : nullptr))) return false;
        }
        return true;
    }
    ~Bus() {
        for (auto v : voices) if (v) v->DestroyVoice();
        if (master) master->DestroyVoice();
        if (engine) engine->Release();
    }
    static void clear(IXAudio2SourceVoice* v) {
        v->Stop();
        v->FlushSourceBuffers();
    }
};
}
#define API extern "C" __declspec(dllexport)
API Bus* OpenFeedback(int silent) {
    auto b = new(std::nothrow) Bus();
    if (b && !b->init(silent != 0)) { delete b; return nullptr; }
    return b;
}
API void CloseFeedback(Bus* b) { delete b; }
API int LoadFeedback(Bus* b, int key, const BYTE* wave, int bytes) {
    if (!b || !wave || key<0 || key>=count || !b->samples[key].empty() || bytes<=44 || bytes>1000000) return 0;
    if (memcmp(wave, "RIFF",4) || memcmp(wave+8, "WAVEfmt ",8) || memcmp(wave+36,"data",4)) return 0;
    WAVEFORMATEX format{};
    memcpy(&format, wave+20, 16);
    if (format.wFormatTag!=1 || format.nChannels!=1 || format.nSamplesPerSec!=44100 || format.wBitsPerSample!=16) return 0;
    try { b->samples[key].assign(wave+44, wave+bytes); } catch (...) { return 0; }
    return 1;
}
API int PlayFeedback(Bus* b, int key, int volume) {
    if (!b || key<0 || key>=count || volume<=0 || volume>100 || b->samples[key].empty()) return 0;
    // Hover has its own small pool. A mouse sweep cannot displace a press.
    // Never append a sound behind the tail of an earlier sound.
    auto v = b->voices[key==0 ? b->hover++%3 : 3+b->action++%(slots-3)];
    XAUDIO2_VOICE_STATE status{};
    v->GetState(&status, XAUDIO2_VOICE_NOSAMPLESPLAYED);
    if (status.BuffersQueued) Bus::clear(v);
    XAUDIO2_BUFFER clip{};
    clip.pAudioData=b->samples[key].data();
    clip.AudioBytes=static_cast<UINT32>(b->samples[key].size());
    clip.Flags=XAUDIO2_END_OF_STREAM;
    if (FAILED(v->SetVolume(volume*.01f)) || FAILED(v->SubmitSourceBuffer(&clip))) return 0;
    return SUCCEEDED(v->Start()) ? 1 : 0;
}
API void SilenceFeedback(Bus* b) { if (b) for (auto v : b->voices) Bus::clear(v); }
API unsigned FeedbackStarted(Bus* b) { return b ? b->meter.starts.load(std::memory_order_relaxed) : 0; }
