# AniList

Tsundoku needs an AniList API client so that users can link their AniList accounts. The client is registered once per installation. Searching AniList and adding series work without it.

## Prerequisites

- The [first-run setup](operations.md#first-start-and-setup-token) is complete. The redirect URL is built from the public base URL entered there.
- An AniList account that owns the API client.

## Register the API client

1. Open **Settings → System settings** (`/settings/system`) in Tsundoku and copy the **Redirect URL**, for example `https://app.example.com/api/anilist/callback`.
2. Sign in to AniList, open <https://anilist.co/settings/developer> and choose **Create New Application**.
3. Enter a name, for example `Tsundoku`, and the redirect URL. It must match the URL shown by Tsundoku exactly.
4. Copy the client ID and the client secret into the fields on the system settings page and save. No restart is required.

Tsundoku stores the client secret encrypted and never shows it again.

## Link an account

Every user links their own AniList account. Two users may link the same one.

1. Open **Settings** (`/settings`) and choose **Link AniList account**.
2. Sign in to AniList if necessary and approve the access within 15 minutes. AniList returns you to the settings page, which shows the linked account and the date the link expires.

- **Link again:** a link is valid for one year and cannot be extended. Choose **Link again** to renew it or to link another account. This also updates the name and the avatar. Linking another account removes the reading progress of the previous one from Tsundoku.
- **Unlink:** choose **Unlink** and confirm. Tsundoku removes the account, its access token and your reading progress. To revoke the access at AniList as well, remove the application in the settings of your AniList account.

Tsundoku reads your progress (volumes, chapters and list status) from AniList every hour and never changes your list. It only stores the progress for series of the collection, so a series that is added later gets its progress with the next synchronization. To synchronize at once, for example right after linking or after adding a series, choose **Sync reading progress** on the settings page. This is possible once per minute. If AniList no longer accepts the access, the settings page shows the link as expired. Your progress stays, but is not updated until you link the account again.

If the request is reported as invalid, start again from the address under which Tsundoku is registered at AniList: the link has to be started and finished in the same browser and on the same host.

## Change the API client

- **Public base URL changed:** update the redirect URL of the application at AniList to the one shown on the system settings page.
- **Switch to another application:** enter its client ID and its client secret together. If the secret field stays empty, Tsundoku keeps the secret of the previous application, which does not belong to the new ID.
- **Existing links:** accounts that are already linked stay linked when the client is changed or removed. New links use the new client.
- **Remove the client:** clear the client ID and save. This removes the client ID and the client secret from Tsundoku. AniList does not allow deleting an application, so it remains in your AniList account.
