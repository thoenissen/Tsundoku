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

## Change the API client

- **Public base URL changed:** update the redirect URL of the application at AniList to the one shown on the system settings page.
- **Switch to another application:** enter its client ID and its client secret together. If the secret field stays empty, Tsundoku keeps the secret of the previous application, which does not belong to the new ID.
- **Remove the client:** clear the client ID and save. This removes the client ID and the client secret from Tsundoku. AniList does not allow deleting an application, so it remains in your AniList account.
