"""Local English voice for the DevKit companion. No audio or text is saved."""
import contextlib
import ctypes
import io
import os
import threading
import json
import sys
import wave
import winsound
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HOME = Path(__file__).resolve().parents[2] / "runtime" / "speech-en"
CUDA = HOME / "cuda"
accelerate = (CUDA / "onnxruntime" / "capi" / "onnxruntime_providers_cuda.dll").is_file()
if accelerate:
    # This private worker alone sees the optional GPU dependencies.
    sys.path.insert(0, str(CUDA))
    folders = [str(b) for b in CUDA.glob("nvidia/*/bin")]
    dll_paths = [os.add_dll_directory(b) for b in folders]
    os.environ["PATH"] = os.pathsep.join(folders + [os.environ.get("PATH", "")])

import numpy as np
import onnxruntime as ort
from kokoro_onnx import Kokoro
from phonemizer.backend import EspeakBackend

ort.set_default_logger_severity(3)
output_lock = threading.Lock()


def reply(**fields):
    with output_lock:
        sys.__stdout__.write(json.dumps(fields) + "\n")
        sys.__stdout__.flush()


def load(gpu=accelerate):
    home = HOME
    options = ort.SessionOptions()
    options.intra_op_num_threads = 4
    options.inter_op_num_threads = 1
    options.add_session_config_entry("session.intra_op.allow_spinning", "0")
    options.log_severity_level = 3
    providers = ["CPUExecutionProvider"]
    if gpu and "CUDAExecutionProvider" in ort.get_available_providers():
        providers.insert(0, ("CUDAExecutionProvider", {
            "device_id": 0, "cudnn_conv_algo_search": "HEURISTIC",
            "cudnn_conv_use_max_workspace": "0", "gpu_mem_limit": 1300 * 1024 * 1024,
            "arena_extend_strategy": "kSameAsRequested",
        }))
    # stdout is dedicated to the caption protocol.
    with contextlib.redirect_stdout(sys.stderr):
        try:
            if len(providers) > 1:
                ort.preload_dlls(directory="")
            session = ort.InferenceSession(str(home / "kokoro-v1.0.onnx"), options, providers=providers)
        except Exception:
            if not gpu:
                raise
            return load(False)
    engine = Kokoro.from_session(session, str(home / "voices-v1.0.bin"))
    # In Kokoro v1, the decoder and prosody predictor take separate halves
    # of each length-conditioned style vector. Keep the light register even
    # when the delivery relaxes. English pronunciation stays with en-us.
    alpha, soft, light, calm, clear, bella = (
        engine.get_voice_style(key) for key in
        ("jf_alpha", "af_nicole", "jf_tebukuro", "jf_nezumi", "bf_isabella", "af_bella")
    )
    tone = .26 * light + .17 * calm + .22 * alpha + .32 * soft + .03 * bella
    cadence = .41 * calm + .17 * light + .20 * soft + .11 * alpha + .11 * clear
    voice = np.concatenate((tone[..., :128], cadence[..., 128:]), axis=-1)
    phonemes = EspeakBackend(language="en-us", preserve_punctuation=True, with_stress=True)
    return engine, voice, phonemes


def presence_filter():
    # Smooth shelves below the vowel and upper consonant bands (24 kHz).
    x = np.arange(-48, 49)
    def low(hz):
        f = hz / 12000
        taps = f * np.sinc(f * x) * np.hanning(x.size)
        return taps / taps.sum()
    return 3.45 * (x == 0) - 1.56 * low(3200) - .72 * low(880) - .42 * low(390)


PRESENCE = presence_filter()


def trim_pauses(samples, rate, tail, keep):
    # The continuous export can leave ~650 ms of low-level noise after a
    # phrase. Leave consonants, breaths and ordinary punctuation alone.
    size = rate // 100
    blocks = np.pad(samples, (0, -samples.size % size)).reshape(-1, size)
    rms = np.sqrt((blocks * blocks).mean(axis=1))
    voiced = np.flatnonzero(rms > max(.00025, float(rms.max()) * .002))
    if not voiced.size:
        raise ValueError("Empty synthesis")
    last = (voiced[-1] + 1) * size
    stop = last + int(rate * tail)
    if stop < samples.size:
        samples = samples[:stop].copy()
        fade = rate // 125
        samples[-fade:] *= np.linspace(1, 0, fade)
    # Kokoro can also leave a full second of near-silence at internal
    # sentence breaks. Shorten only the middle of long, unvoiced runs.
    pauses = np.flatnonzero(np.diff(voiced) > keep + 9)
    for i in pauses[::-1]:
        left = (voiced[i] + 1 + keep // 2) * size
        right = (voiced[i + 1] - (keep - keep // 2)) * size
        overlap = size // 2
        ramp = np.linspace(0, 1, overlap, dtype=np.float32)
        join = samples[left:left + overlap] * (1 - ramp) + samples[right:right + overlap] * ramp
        samples = np.concatenate((samples[:left], join, samples[right + overlap:]))
        last -= right - left
    return samples, last


def pitch_balance(samples, rate):
    # Estimate local register on overlapping, downsampled 40 ms frames.
    # Unvoiced consonants are left neutral. Smooth before resampling so that
    # a pitch estimate can never produce a sudden change in playback rate.
    step = rate // 100
    if samples.size < 4 * step:
        return 1.
    frames = np.lib.stride_tricks.sliding_window_view(samples[::4], step)[::step // 4]
    mag = np.abs(np.fft.rfft(frames * np.hanning(step), n=512))
    ac = np.fft.irfft(mag * mag)
    peak = ac[:, 17:38].argmax(axis=1) + 17
    power = ac[:, 0]
    strength = ac[np.arange(len(ac)), peak] / np.maximum(power, 1e-6)
    confidence = np.clip((strength - .48) * 3, 0., 1.) * np.clip(power / .015, 0., 1.)
    tilt = np.clip(.39 * (255. * peak / (rate / 4) - 1.), -.055, .065)
    kernel = np.hanning(15)
    values = np.convolve(np.pad(tilt * confidence, 7), kernel / kernel.sum(), mode="valid")
    return 1. + np.interp(np.arange(len(samples)), (2 + np.arange(len(ac))) * step, values)


def render(model, text, level):
    engine, voice, phonemes = model
    text = text.replace("...", ", ").replace("…", ", ")
    ipa = phonemes.phonemize([text], strip=True)[0]
    greeting = text.lower().startswith(("hello,", "hi,", "hey,"))
    speed = .857 if greeting else .88 + (.02 if len(ipa) > 95 else 0)
    samples, rate = engine.create(ipa, voice=voice, speed=speed, is_phonemes=True,
                                  continuous=True, sentence_pause=.23, clause_pause=.10)
    tail_time = .065 if text.rstrip().endswith((",", ";", ":")) else .1325
    samples, last = trim_pauses(samples.reshape(-1), rate, tail_time, 37)
    # Ease out of the last syllable without flattening a real question.
    width = min(.32 * rate, last * .40)
    t = np.clip((np.arange(samples.size) - last + width) / max(1, width), 0, 1)
    tail = t * t * (3 - 2 * t)
    fall = .008 if text.rstrip().endswith("?") else .018
    playback = 1.023 * pitch_balance(samples, rate) * (1 - fall * tail)
    clock = np.cumsum(1.0 / playback)
    samples = np.interp(np.arange(1, clock[-1]), clock, samples * (1 - .18 * tail))
    # A short, symmetric filter adds soft consonant detail without stretching
    # the audio or introducing latency between the voice and lip envelope.
    samples = np.convolve(samples, PRESENCE, mode="same")
    samples *= .62
    if samples.size < rate * .04 or np.max(np.abs(samples)) < .001:
        raise ValueError("Empty synthesis")
    width = rate // 50
    blocks = np.pad(samples, (0, -samples.size % width)).reshape(-1, width)
    rms = np.sqrt((blocks * blocks).mean(axis=1))
    mouth = np.sqrt(np.clip(rms / max(.001, np.percentile(rms, 94)) - .04, 0, 1))
    levels = np.rint(np.convolve(mouth, [.18, .60, .22], mode="same") * 100).astype(int).tolist()
    pcm = (np.clip(samples * min(100, max(1, level)) / 100, -1, 1) * 32767).astype("<i2")
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as f:
        f.setparams((1, 2, rate, 0, "NONE", "not compressed"))
        f.writeframes(pcm.tobytes())
    return buffer.getvalue(), levels, len(pcm) / rate


def play(clip, stopped, token):
    if stopped.is_set():
        return
    try:
        audio, lip, duration = clip
        if "--check" in sys.argv:
            reply(speechId=token, lip=lip)
            stopped.wait(duration)
        else:
            # Keep the WAV buffer alive through playback. Only this worker's
            # private player is stopped, never the user's system audio.
            sound = ctypes.WinDLL("winmm").PlaySoundW
            sound.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_uint]
            raw = ctypes.create_string_buffer(audio)
            flags = winsound.SND_MEMORY | winsound.SND_ASYNC | winsound.SND_NODEFAULT
            if not sound(raw, None, flags):
                raise OSError("Audio unavailable")
            try:
                reply(speechId=token, lip=lip)
                stopped.wait(duration + .035)
            finally:
                sound(None, None, 0)
        if not stopped.is_set():
            reply(speechId=token, lip=[])
    except Exception as exc:
        reply(speechId=token, error=type(exc).__name__)


def main():
    model = load()
    stopped = threading.Event()

    def prepare(job, stop):
        nonlocal model
        if stop.is_set():
            return
        token = job.get("speechId", 0)
        args = (job["text"], job["level"])
        try:
            try:
                clip = render(model, *args)
            except Exception:
                if "CUDAExecutionProvider" not in model[0].sess.get_providers():
                    raise
                # Release device buffers before retrying on the CPU.
                model = None
                model = load(False)
                clip = render(model, *args)
            if not stop.is_set() and not job.get("warm"):
                playback.submit(play, clip, stop, token)
        except Exception as exc:
            if not stop.is_set() and not job.get("warm"):
                playback.submit(reply, speechId=token, error=type(exc).__name__)

    # Leave stdin responsive to cancellation even during inference. The
    # desktop queues at most three phrases. Both stages preserve their order.
    with ThreadPoolExecutor(max_workers=1) as playback, ThreadPoolExecutor(max_workers=1) as synth:
        if "--prime" in sys.argv:
            # Initialize the GPU kernels during model warmup. No audio is played.
            synth.submit(prepare, {"text": "Hi.", "level": 20, "warm": True}, stopped)
        for line in sys.stdin.buffer:
            job = json.loads(line.decode("utf-8"))
            if "cancel" in job:
                stopped.set()
                stopped = threading.Event()
                reply(speechId=job["cancel"], lip=[])
            else:
                synth.submit(prepare, job, stopped)
        stopped.set()


if __name__ == "__main__":
    main()
