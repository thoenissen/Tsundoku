// Camera and decoder of the barcode scanner. The component BarcodeScanner loads this module when it is shown,
// so the decoder of about 1 MB is not part of the start of the app.

import { prepareZXingModule, purgeZXingModule, readBarcodes } from '../lib/zxing-wasm/es/reader/index.js';

// A plain facingMode is a preference, so a device with only a front camera or a webcam works as well.
const cameraConstraints = {
    audio: false,
    video: { facingMode: 'environment', width: { ideal: 1920 }, height: { ideal: 1080 } }
};

// Without locateFile the library loads its WebAssembly from a CDN, which the Content Security Policy blocks.
// The library compares the overrides by reference and would create another decoder for a new function.
const decoderOverrides = {
    locateFile: file => new URL(`../lib/zxing-wasm/reader/${file}`, import.meta.url).href
};

const readerOptions = {
    formats: ['EAN13'],
    eanAddOnSymbol: 'Ignore',
    tryHarder: true,
    tryRotate: true
};

// Pause between two frames in milliseconds. The decoder runs on the main thread, which needs time for the UI.
const framePause = 100;

async function loadDecoder() {
    try {
        await prepareZXingModule({ overrides: decoderOverrides, fireImmediately: true });
    } catch (error) {
        // The library keeps the failed attempt, so without this every later attempt would fail as well.
        purgeZXingModule();

        throw error;
    }
}

function releaseCamera(stream) {
    for (const track of stream.getTracks()) {
        track.stop();
    }
}

// Maps a rejection of getUserMedia to the name of a BarcodeScannerState.
function getCameraFailure(error) {
    switch (error?.name) {
        case 'NotAllowedError':
            return 'PermissionDenied';

        case 'NotFoundError':
        case 'OverconstrainedError':
            return 'CameraNotFound';

        case 'NotReadableError':
        case 'AbortError':
            return 'CameraUnavailable';

        case 'NotSupportedError':
            return 'NotSupported';

        default:
            return 'Failed';
    }
}

// Creates a scanner that shows the camera in the video element and reports to the .NET object:
// OnBarcodesRead with all texts of a frame, and OnCameraStopped when the camera stops without a call of stop.
export function createScanner(video, reference) {
    const canvas = document.createElement('canvas');
    const context = canvas.getContext('2d', { willReadFrequently: true });

    // The current attempt to use the camera; null while the scanner is stopped.
    let session = null;

    // Can be called at any time, also repeatedly and while start is pending.
    function stop() {
        const stopped = session;

        session = null;

        if (stopped === null) {
            return;
        }

        stopped.listeners.abort();

        if (stopped.stream !== null) {
            releaseCamera(stopped.stream);
        }

        video.srcObject = null;
    }

    // Ends an attempt. An attempt that was stopped in the meantime has no failure to report.
    function endAttempt(current, state) {
        if (session !== current) {
            return { state: 'Idle', hasTorch: false };
        }

        stop();

        return { state, hasTorch: false };
    }

    // Returns the name of a BarcodeScannerState and whether the light of the camera can be switched.
    async function start() {
        stop();

        const current = { stream: null, listeners: new AbortController() };

        session = current;

        if (!navigator.mediaDevices?.getUserMedia) {
            return endAttempt(current, 'NotSupported');
        }

        // The camera is requested first, while the browser still regards the call as a result of the tap.
        const cameraRequest = navigator.mediaDevices.getUserMedia(cameraConstraints);
        const decoderRequest = loadDecoder();

        // Nobody awaits the decoder if the camera fails; its failure must not become an unhandled rejection.
        decoderRequest.catch(() => { });

        let stream;

        try {
            stream = await cameraRequest;
        } catch (error) {
            return endAttempt(current, getCameraFailure(error));
        }

        // The user may have left the page while the browser asked for the permission.
        if (session !== current) {
            releaseCamera(stream);

            return endAttempt(current, 'Idle');
        }

        current.stream = stream;

        try {
            // Setting the attribute alone, as Blazor does, does not mute a video, and only muted videos may play without a gesture.
            video.muted = true;
            video.playsInline = true;
            video.srcObject = stream;

            await video.play();
        } catch {
            // The camera is allowed here, so the names of the errors have another meaning than for getUserMedia.
            return endAttempt(current, 'CameraUnavailable');
        }

        try {
            await decoderRequest;
        } catch (error) {
            console.error('The barcode decoder could not be loaded.', error);

            return endAttempt(current, 'Failed');
        }

        // Nothing reports it again if the app went to the background while the scanner was starting.
        if (session !== current || document.visibilityState === 'hidden') {
            return endAttempt(current, 'Idle');
        }

        const [track] = stream.getVideoTracks();

        if (track.readyState === 'ended') {
            return endAttempt(current, 'CameraUnavailable');
        }

        const { signal } = current.listeners;

        track.addEventListener('ended', () => stopUnasked(current), { signal });
        document.addEventListener('visibilitychange', () => {
            if (document.visibilityState === 'hidden') {
                stopUnasked(current);
            }
        }, { signal });

        scan(current);

        // Chrome on Android knows the capabilities only after the video has started.
        return { state: 'Running', hasTorch: Boolean(track.getCapabilities?.().torch) };
    }

    function stopUnasked(current) {
        if (session !== current) {
            return;
        }

        stop();
        reference.invokeMethodAsync('OnCameraStopped').catch(error => console.error(error));
    }

    async function scan(current) {
        while (session === current) {
            try {
                const texts = await readFrame();

                if (session === current && texts.length > 0) {
                    report(current, texts);
                }
            } catch (error) {
                // A single frame must not end the scanning.
                console.error('The camera image could not be read.', error);
            }

            await new Promise(resolve => setTimeout(resolve, framePause));
        }
    }

    async function readFrame() {
        if (video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA || video.videoWidth === 0) {
            return [];
        }

        if (canvas.width !== video.videoWidth || canvas.height !== video.videoHeight) {
            canvas.width = video.videoWidth;
            canvas.height = video.videoHeight;
        }

        context.drawImage(video, 0, 0);

        const results = await readBarcodes(context.getImageData(0, 0, canvas.width, canvas.height), readerOptions);

        return results.map(result => result.text);
    }

    // Does not wait for the component, so a slow page does not stop the scanning.
    function report(current, texts) {
        reference.invokeMethodAsync('OnBarcodesRead', texts).catch(error => {
            if (session === current) {
                console.error(error);
            }
        });
    }

    // Returns whether the camera accepted the change.
    async function setTorch(isOn) {
        const track = session?.stream?.getVideoTracks()[0];

        if (!track) {
            return false;
        }

        try {
            await track.applyConstraints({ advanced: [{ torch: isOn }] });

            return true;
        } catch {
            return false;
        }
    }

    return { start, stop, setTorch };
}
