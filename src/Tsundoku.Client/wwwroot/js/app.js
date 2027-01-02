'use strict';

(function () {
    const tsundoku = window.tsundoku = window.tsundoku || {};

    // Shown by Blazor when an unhandled error occurs. It must work before the localized resources are loaded.
    const errorTexts = {
        en: { message: 'An unexpected error has occurred.', reload: 'Reload' },
        de: { message: 'Ein unerwarteter Fehler ist aufgetreten.', reload: 'Neu laden' }
    };

    const defaultLanguage = 'en';

    // Returns the supported language of a culture name (for example 'de' for 'de-AT'), or null if it is not supported.
    function matchLanguage(language) {
        const primary = (language || '').trim().split(/[-_]/)[0].toLowerCase();

        return Object.prototype.hasOwnProperty.call(errorTexts, primary) ? primary : null;
    }

    function readStoredLanguage() {
        try {
            return window.localStorage.getItem('tsundoku.culture');
        } catch {
            return null;
        }
    }

    // Languages of the browser in the order of preference of the user.
    function getBrowserLanguages() {
        const languages = Array.isArray(navigator.languages) && navigator.languages.length > 0
            ? navigator.languages
            : [navigator.language];

        return languages.filter(language => typeof language === 'string' && language.length > 0);
    }

    function getPreferredLanguage() {
        for (const language of getBrowserLanguages()) {
            const match = matchLanguage(language);

            if (match) {
                return match;
            }
        }

        return defaultLanguage;
    }

    tsundoku.getBrowserLanguages = function () {
        return Array.from(getBrowserLanguages());
    };

    tsundoku.setLanguage = function (language) {
        const resolved = matchLanguage(language) || defaultLanguage;
        const texts = errorTexts[resolved];

        document.documentElement.lang = resolved;

        const errorUi = document.getElementById('blazor-error-ui');

        if (errorUi) {
            errorUi.querySelector('.blazor-error-ui__message').textContent = texts.message;
            errorUi.querySelector('.reload').textContent = texts.reload;
        }
    };

    tsundoku.setLanguage(matchLanguage(readStoredLanguage()) || getPreferredLanguage());

    // The reload link must reload the page; without this handler the navigation of Blazor intercepts the click.
    const reloadLink = document.querySelector('#blazor-error-ui .reload');

    if (reloadLink) {
        reloadLink.addEventListener('click', event => {
            event.preventDefault();
            window.location.reload();
        });
    }

    // Reports changes of the connection for the lifetime of the app and returns the current state.
    tsundoku.connectivity = {
        subscribe(reference) {
            for (const type of ['online', 'offline']) {
                window.addEventListener(type, () => reference.invokeMethodAsync('OnConnectivityChanged', navigator.onLine));
            }

            return navigator.onLine;
        }
    };

    // Posts a form and thereby leaves the page. With the back button, the browser can restore the page as it was left, with its data in
    // memory, so it is loaded again in this case.
    tsundoku.submitForm = function (form) {
        window.addEventListener('pageshow', event => {
            if (event.persisted) {
                window.location.reload();
            }
        });

        form.submit();
    };

    tsundoku.covers = {
        // Scales an image down until both edges have at most the given length and returns it as JPEG, or null if the data cannot be read as an image.
        async scaleDown(data, contentType, maxLength) {
            const url = URL.createObjectURL(new Blob([data], { type: contentType }));

            try {
                const image = new Image();

                image.src = url;

                try {
                    await image.decode();
                } catch {
                    return null;
                }

                const ratio = Math.min(1, maxLength / image.naturalWidth, maxLength / image.naturalHeight);
                const canvas = document.createElement('canvas');

                canvas.width = Math.max(1, Math.round(image.naturalWidth * ratio));
                canvas.height = Math.max(1, Math.round(image.naturalHeight * ratio));

                const context = canvas.getContext('2d');

                // JPEG has no transparency; without a background, transparent areas would become black.
                context.fillStyle = '#ffffff';
                context.fillRect(0, 0, canvas.width, canvas.height);
                context.imageSmoothingQuality = 'high';
                context.drawImage(image, 0, 0, canvas.width, canvas.height);

                const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85));

                return blob ? new Uint8Array(await blob.arrayBuffer()) : null;
            } finally {
                URL.revokeObjectURL(url);
            }
        }
    };

    // Service worker registration and update notification
    let waitingWorker = null;
    let subscriber = null;
    let isReloading = false;

    function notifySubscriber() {
        if (waitingWorker && subscriber) {
            subscriber.invokeMethodAsync('OnUpdateAvailable');
        }
    }

    function trackInstallingWorker(worker) {
        worker.addEventListener('statechange', () => {
            // Without a controller this is the first installation, not an update.
            if (worker.state === 'installed' && navigator.serviceWorker.controller) {
                waitingWorker = worker;
                notifySubscriber();
            }
        });
    }

    function trackRegistration(registration) {
        if (registration.waiting && navigator.serviceWorker.controller) {
            waitingWorker = registration.waiting;
            notifySubscriber();
        }

        if (registration.installing) {
            trackInstallingWorker(registration.installing);
        }

        registration.addEventListener('updatefound', () => trackInstallingWorker(registration.installing));

        document.addEventListener('visibilitychange', () => {
            if (document.visibilityState === 'visible') {
                registration.update().catch(() => { });
            }
        });
    }

    if ('serviceWorker' in navigator) {
        navigator.serviceWorker
            .register('service-worker.js', { updateViaCache: 'none' })
            .then(trackRegistration)
            .catch(error => console.warn('The service worker could not be registered.', error));

        navigator.serviceWorker.addEventListener('controllerchange', () => {
            if (isReloading === false) {
                isReloading = true;
                window.location.reload();
            }
        });
    }

    tsundoku.serviceWorker = {
        subscribe(reference) {
            subscriber = reference;
            notifySubscriber();
        },

        unsubscribe() {
            subscriber = null;
        },

        activateUpdate() {
            if (waitingWorker) {
                waitingWorker.postMessage({ type: 'SKIP_WAITING' });
            } else {
                window.location.reload();
            }
        }
    };
})();
