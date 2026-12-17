# DevKit 音乐与问候语

## 晴日

- [Lobby Time](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1600054)
- [George Street Shuffle](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1300035)
- [Easy Lemon](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1200076)

## 雨夜

- [Night in Venice](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1900056)
- [Just As Soon](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1100185)
- [Cool Vibes](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1100863)

All six recordings are by Kevin MacLeod ([incompetech.com](https://incompetech.com/)) and licensed under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/).

The source MP3s were stripped of non-audio streams and retagged with credits. Cool Vibes was also raised by 7.6 dB and re-encoded at 256 kb/s. DevKit adjusts playback volume per track and lowers the music during speech. The bundled levels.bin contains frequency levels derived from the same six tracks under the same license. Rebuild it with `node levels.cjs`.

## 角色问答开场语音

日语问候使用 [VOICEVOX:ナースロボ＿タイプＴ](https://voicevox.hiroshiba.jp/product/nurserobo_typet/)（ノーマル）。英语问候使用 Kokoro v1.0 和客户端的「轻声微倦」配置。两个 WAV 文件只包含固定问候语，配套的 .lip 文件记录每 20 毫秒的口型强度。上述音乐授权仅适用于音乐和对应的频谱数据。
