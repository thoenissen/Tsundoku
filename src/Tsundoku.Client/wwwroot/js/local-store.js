// Stores the collection and the signed-in user in IndexedDB. Only the service LocalStore uses this module.

const databaseName = 'tsundoku';

// A new object store needs a higher version; the upgrade creates the stores that are missing.
const databaseVersion = 1;

// One object store per list of SyncChangesResponse, with the name of its JSON property.
const entityStores = [
    'series',
    'editions',
    'volumes',
    'orders',
    'orderItems',
    'readingProgress',
    'volumeReadOverrides',
    'unresolvedScans',
    'users'
];

const metadataStore = 'metadata';
const allStores = [...entityStores, metadataStore];

// Keys of the metadata: the cursor and everything else that belongs to the stored entities, and the signed-in user.
const collectionKey = 'collection';
const userKey = 'user';

// Promise of the open connection, or null if there is none.
let connection = null;

function connect() {
    connection ??= open().catch(error => {
        connection = null;

        throw error;
    });

    return connection;
}

function open() {
    return new Promise((resolve, reject) => {
        const request = indexedDB.open(databaseName, databaseVersion);
        let isBlocked = false;

        request.onupgradeneeded = () => {
            const database = request.result;

            for (const name of entityStores) {
                if (database.objectStoreNames.contains(name) === false) {
                    database.createObjectStore(name, { keyPath: 'id' });
                }
            }

            if (database.objectStoreNames.contains(metadataStore) === false) {
                database.createObjectStore(metadataStore);
            }
        };

        request.onsuccess = () => {
            const database = request.result;

            if (isBlocked) {
                database.close();

                return;
            }

            // Another tab with a newer version of the app waits until this connection is closed.
            database.onversionchange = () => {
                database.close();
                connection = null;
            };

            database.onclose = () => {
                connection = null;
            };

            resolve(database);
        };

        request.onerror = () => reject(request.error);

        // A tab with an older version of the app still uses the database. The app does not wait for it.
        request.onblocked = () => {
            isBlocked = true;
            reject(new Error('The database is used by another tab.'));
        };
    });
}

// Runs an action in one transaction. Its result is read after the transaction has ended.
async function run(stores, mode, action) {
    const database = await connect();

    return new Promise((resolve, reject) => {
        const transaction = database.transaction(stores, mode);
        let getResult = null;

        transaction.oncomplete = () => resolve(getResult?.());
        transaction.onabort = () => reject(transaction.error ?? new Error('The transaction was aborted.'));

        getResult = action(transaction);
    });
}

// Decides whether changes may be written. Several tabs share the database, but each has a cursor of its own. Changes that do not continue
// the stored state would leave a gap the stored cursor hides. Skipping them is harmless: the next start pulls them again.
function canApply(stored, changes, since, format) {
    if (changes.isComplete) {
        return true;
    }

    return stored !== undefined
        && stored.databaseId === changes.databaseId
        && stored.format === format
        && since <= stored.cursor
        && stored.cursor <= changes.cursor;
}

// Returns the stored collection in the shape of a change feed and the format it was saved with, or null if there is none.
export function loadCollection() {
    return run(allStores, 'readonly', transaction => {
        const metadata = transaction.objectStore(metadataStore).get(collectionKey);
        const entities = entityStores.map(name => [name, transaction.objectStore(name).getAll()]);

        return () => {
            if (metadata.result === undefined) {
                return null;
            }

            const { cursor, databaseId, timeZone, format } = metadata.result;
            const changes = { cursor, databaseId, timeZone, isComplete: true };

            for (const [name, request] of entities) {
                changes[name] = request.result;
            }

            return { format, changes };
        };
    });
}

// Saves the changes of a pull together with their cursor. A complete response replaces everything stored before.
export function saveChanges(changes, since, format) {
    return run(allStores, 'readwrite', transaction => {
        const metadata = transaction.objectStore(metadataStore);
        const stored = metadata.get(collectionKey);

        stored.onsuccess = () => {
            if (canApply(stored.result, changes, since, format) === false) {
                return;
            }

            for (const name of entityStores) {
                const store = transaction.objectStore(name);

                if (changes.isComplete) {
                    store.clear();
                }

                for (const entity of changes[name]) {
                    store.put(entity);
                }
            }

            const { cursor, databaseId, timeZone } = changes;

            metadata.put({ cursor, databaseId, timeZone, format }, collectionKey);
        };
    });
}

// Returns the stored user, or null if there is none.
export function loadUser() {
    return run([metadataStore], 'readonly', transaction => {
        const user = transaction.objectStore(metadataStore).get(userKey);

        return () => user.result ?? null;
    });
}

export function saveUser(user) {
    return run([metadataStore], 'readwrite', transaction => {
        transaction.objectStore(metadataStore).put(user, userKey);
    });
}

// Removes everything. The database itself stays, because deleting it would wait for other tabs.
export function clear() {
    return run(allStores, 'readwrite', transaction => {
        for (const name of allStores) {
            transaction.objectStore(name).clear();
        }
    });
}
