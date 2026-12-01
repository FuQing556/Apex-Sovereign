"""Render a seamless stereo night-rain bed with diffuse hiss and nearby droplets."""
from pathlib import Path
import wave

import numpy as np


def main():
    rng = np.random.default_rng(43291)
    rate = 32000
    count = 8 * rate
    t = np.arange(count) / rate
    freq = np.fft.rfftfreq(count, 1 / rate)
    # The spectrum is circular, so neither end of the eight-second loop fades.
    response = (freq / (freq + 370)) ** 1.2 / (1 + (freq / 4300) ** 2.2)

    def bed():
        band = np.fft.rfft(rng.normal(size=count)) * response
        samples = np.fft.irfft(band, n=count)
        return samples / np.std(samples)

    common = bed()
    audio = np.stack([.080 * common + .102 * bed() for _ in range(2)], axis=1)
    audio *= (1 + .07 * np.sin(t * np.pi / 2 + 1.8))[:, None]
    for onset in rng.integers(0, count, size=790):
        length = int(rate * rng.uniform(.010, .045))
        u = np.arange(length) / rate
        f = rng.uniform(950, 4500)
        phase = 2 * np.pi * f * (u - 4 * u * u)
        envelope = (1 - np.exp(-u * 2100)) * np.exp(-u * rng.uniform(110, 250))
        drop = np.sin(phase) * envelope * rng.uniform(.05, .29)
        angle = rng.uniform(.12, 1.45)
        audio[(onset + np.arange(length)) % count] += drop[:, None] * [np.cos(angle), np.sin(angle)]
    samples = np.int16(np.clip(audio, -.95, .95) * 32767)
    target = Path(__file__).resolve().parents[2] / "Assets/_Project/Audio/Resources/MarinaRainOnPavement.wav"
    with wave.open(str(target), "wb") as stream:
        stream.setparams((2, 2, rate, 0, "NONE", "not compressed"))
        stream.writeframes(samples.astype("<i2").tobytes())


if __name__ == "__main__":
    main()

