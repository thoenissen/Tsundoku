// Sound and vibration after a scan. The page /scan starts and stops it through the service ScanFeedback.

// The names are those of the enum ReceiveOutcome. Frequencies are in hertz, lengths in seconds, vibrations in milliseconds.
const signals = {
    Received: { tones: [{ frequency: 1320, length: 0.12 }], vibration: [80] },
    AlreadyReceived: { tones: [{ frequency: 660, length: 0.1 }, { frequency: 660, length: 0.1 }], vibration: [80, 80, 80] },
    UnknownIsbn: { tones: [{ frequency: 660, length: 0.16 }, { frequency: 440, length: 0.22 }], vibration: [80, 80, 80] },
    Failed: { tones: [{ frequency: 220, length: 0.6 }], vibration: [80, 80, 80] }
};

const tonePause = 0.07;
const volume = 0.3;

// Time in which a tone fades in and out; without it, the start and the end click.
const fade = 0.01;

// The listener of the running feedback and its sound output, which is null until the first tap.
let listeners = null;
let context = null;

// Browsers, above all on iOS, only allow sound that was started in a tap. The output is also suspended when the app was in the
// background, so every tap resumes it.
function unlock() {
    context ??= new AudioContext();

    if (context.state !== 'running') {
        context.resume().catch(() => { });
    }
}

// Waits for the next tap. The capture phase runs before the handler of the tapped button.
export function start() {
    stop();

    listeners = new AbortController();

    document.addEventListener('click', unlock, { capture: true, signal: listeners.signal });
}

// Can be called at any time, also repeatedly.
export function stop() {
    listeners?.abort();
    context?.close().catch(() => { });

    listeners = null;
    context = null;
}

// Gives the signal with a name of ReceiveOutcome.
export function signal(name) {
    const { tones, vibration } = signals[name];

    // Safari on iOS does not support vibration.
    navigator.vibrate?.(vibration);

    // Tones planned for a suspended output would all be played when it is resumed.
    if (context?.state !== 'running') {
        return;
    }

    let time = context.currentTime;

    for (const { frequency, length } of tones) {
        play(frequency, time, length);

        time += length + tonePause;
    }
}

function play(frequency, time, length) {
    const oscillator = new OscillatorNode(context, { frequency });
    const gain = new GainNode(context, { gain: 0 });

    gain.gain.setValueAtTime(0, time);
    gain.gain.linearRampToValueAtTime(volume, time + fade);
    gain.gain.setValueAtTime(volume, time + length - fade);
    gain.gain.linearRampToValueAtTime(0, time + length);

    oscillator.connect(gain).connect(context.destination);
    oscillator.start(time);
    oscillator.stop(time + length);
}
