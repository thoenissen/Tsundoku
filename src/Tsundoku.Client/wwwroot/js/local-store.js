// Stores the collection, the unanswered commands and the signed-in user in IndexedDB. Only the service LocalStore uses this module.

const databaseName = 'tsundoku';

// A new object store needs a higher version; the upgrade creates the stores that are missing.
const databaseVersion = 2;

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

// Commands the server has not answered yet, and refused ones the user has not seen yet. The key gives the order of the dispatches, which the
// identifiers of the commands do not: several are created in the same millisecond.
const outboxStore = 'outbox';
const outboxIndex = 'commandId';

const collectionStores = [...entityStores, metadataStore];
const allStores = [...collectionStores, outboxStore];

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

            if (database.objectStoreNames.contains(outboxStore) === false) {
                database.createObjectStore(outboxStore, { keyPath: 'sequence', autoIncrement: true })
                    .createIndex(outboxIndex, 'commandId', { unique: true });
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

// Changes the record of a command. The change returns the new record, or null to remove it. A command that is not stored is skipped.
function changeCommand(transaction, commandId, change) {
    const request = transaction.objectStore(outboxStore).index(outboxIndex).openCursor(commandId);

    request.onsuccess = () => {
        const cursor = request.result;

        if (cursor === null) {
            return;
        }

        const record = change(cursor.value);

        if (record === null) {
            cursor.delete();
        } else {
            cursor.update(record);
        }
    };
}

function removeFrom(transaction, commandIds) {
    for (const commandId of commandIds) {
        changeCommand(transaction, commandId, () => null);
    }
}

// Returns the stored collection in the shape of a change feed and the format it was saved with, or null if there is none.
export function loadCollection() {
    return run(collectionStores, 'readonly', transaction => {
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

// Saves the changes of a pull together with their cursor. A complete response replaces everything stored before. The commands are removed in
// any case: the server has applied them, whether the changes are saved or skipped.
export function saveChanges(changes, since, format, acknowledgedCommands) {
    return run(allStores, 'readwrite', transaction => {
        removeFrom(transaction, acknowledgedCommands);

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

// Returns the stored commands in the order in which they were saved.
export function loadOutbox() {
    return run([outboxStore], 'readonly', transaction => {
        const records = transaction.objectStore(outboxStore).getAll();

        return () => records.result;
    });
}

// Adds commands and removes the ones whose cover is no longer wanted.
export function saveCommands(commands, droppedCovers) {
    return run([outboxStore], 'readwrite', transaction => {
        removeFrom(transaction, droppedCovers);

        for (const command of commands) {
            transaction.objectStore(outboxStore).add(command);
        }
    });
}

// Removes the image after the upload. The command keeps its place.
export function dropCoverImage(commandId) {
    return run([outboxStore], 'readwrite', transaction => {
        changeCommand(transaction, commandId, record => ({ ...record, cover: null }));
    });
}

// Marks commands as refused. The argument maps their identifiers to the reasons.
export function refuseCommands(refusals) {
    return run([outboxStore], 'readwrite', transaction => {
        for (const [commandId, refusal] of Object.entries(refusals)) {
            changeCommand(transaction, commandId, record => ({ ...record, cover: null, refusal }));
        }
    });
}

export function removeCommands(commandIds) {
    return run([outboxStore], 'readwrite', transaction => removeFrom(transaction, commandIds));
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
