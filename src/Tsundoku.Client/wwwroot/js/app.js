'use strict';

(function () {
    const tsundoku = window.tsundoku = window.tsundoku || {};

    // Shown by Blazor when an unhandled error occurs. It must work before the localized resources are loaded.
    const errorTexts = {
        en: { message: 'An unexpected error has occurred.', reload: 'Reload' },
        de: { message: 'Ein unerwarteter Fehler ist aufgetreten.', reload: 'Neu laden' }
    };

    function resolveLanguage(language) {
        return (language || '').toLowerCase().startsWith('de') ? 'de' : 'en';
    }

    function readStoredLanguage() {
        try {
            return window.localStorage.getItem('tsundoku.culture');
        } catch {
            return null;
        }
    }

    tsundoku.setLanguage = function (language) {
        const resolved = resolveLanguage(language);
        const texts = errorTexts[resolved];

        document.documentElement.lang = resolved;

        const errorUi = document.getElementById('blazor-error-ui');

        if (errorUi) {
            errorUi.querySelector('.blazor-error-ui__message').textContent = texts.message;
            errorUi.querySelector('.reload').textContent = texts.reload;
        }
    };

    tsundoku.setLanguage(readStoredLanguage() || navigator.language);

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
