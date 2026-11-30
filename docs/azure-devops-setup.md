# Azure DevOps credential setup

Set up reusable publishing credentials first, then configure the project-specific pipeline values.
This walkthrough describes the intended setup; it does not mean the Azure DevOps resources already exist.
See [build-pipeline.md](build-pipeline.md) for the pipeline stages and current configuration.

Azure DevOps creates Library items inside a project. Naming a variable group "shared" does not make it
available across the organization. Cross-project variable-group sharing needs explicit configuration;
the [variable-group API](https://learn.microsoft.com/en-us/rest/api/azure/devops/distributedtask/variablegroups/update?view=azure-devops-rest-7.1)
exposes project references for this purpose. That wiring can be handled through the Azure CLI later.

## 1. Create the shared token group

1. Open [Datarunner in Azure DevOps](https://dev.azure.com/blipsandblops/Datarunner).
2. Go to **Pipelines → Library → + Variable group**.
3. Name it **`Jam-Release-Auth`**.
4. Add the variable below, and click its padlock to mark it as secret.
5. Click **Save**.

| Name | Value | Secret |
| --- | --- | --- |
| `BUTLER_API_KEY` | The itch.io publishing API key | Yes |

Use the [itch.io API keys page](https://itch.io/user/settings/api-keys) to obtain the key.
If you already authenticated with `butler login`, its existing key is also available in
`~/.config/itch/butler_creds` on Linux. See the
[butler authentication documentation](https://itch.io/docs/butler/login.html).

Leave pipeline permissions restricted for now. Once the pipeline exists, authorize it specifically
under the group's **Pipeline permissions** tab. See
[variable-group permissions](https://learn.microsoft.com/en-us/azure/devops/pipelines/library/variable-groups?view=azure-devops).

## 2. Store the Google service-account key

The current YAML expects a JSON file named `gdrive-service-account.json`. Store it in **Secure files**,
which provides encrypted storage for keys. See
[Microsoft's secure-file instructions](https://learn.microsoft.com/en-us/azure/devops/pipelines/library/secure-files?view=azure-devops).

If you already have the service-account JSON, skip to uploading it. Otherwise:

1. In Google Cloud Console, select the project used for build publishing.
2. Enable **Google Drive API** under **APIs & Services → Library**.
3. Go to **IAM & Admin → Service Accounts → Create service account**.
4. Name it something like `build-publisher`. Drive access comes from Drive sharing; no Google Cloud
   project role is needed for that.
5. Open the account → **Keys → Add key → Create new key → JSON**, then download the file.

See [Google's key creation instructions](https://docs.cloud.google.com/iam/docs/keys-create-delete).

Then in Azure DevOps:

1. Open **Pipelines → Library → Secure files → + Secure file**.
2. Upload the JSON with the exact filename **`gdrive-service-account.json`**.
3. Once the pipeline exists, authorize it specifically through the secure file's **Pipeline permissions**.

Keep the JSON's `client_email` handy for granting Drive access later. Do not commit the key to the
repository. Secure files belong to the project's Library; other Azure DevOps projects need their own upload.

## 3. Create the GitHub service connection

GitHub checkout authentication belongs in a service connection rather than the release variable group.

1. Open **Project settings → Service connections → New service connection → GitHub**.
2. Choose **Grant authorization** and authorize GitHub for access to `todorus/interactive-fiction`.
3. Name the connection **`github.com_todorus`**.
4. Leave **Grant access permission to all pipelines** unchecked. Authorize the intended pipeline once it exists.

See [GitHub service-connection instructions](https://learn.microsoft.com/en-us/azure/devops/pipelines/library/service-endpoints?view=azure-devops).

## 4. Configure project-specific pipeline variables

After the credentials above are saved, configure these values as variables on the Datarunner pipeline:

| Variable | Intended value |
| --- | --- |
| `ITCH_PROJECT` | The itch.io destination as `<user>/<game>`: `todorus/the-price-of-freedom` |
| `GDRIVE_SHARED_DRIVE_ID` | The Google Shared Drive containing the destination |
| `GDRIVE_FOLDER_ID` | The destination folder inside that Shared Drive |

These destination identifiers are project-specific configuration, not credentials.
The current Google upload implementation requires a Shared Drive. Grant the service account access to
the destination as described in [build-pipeline.md](build-pipeline.md).

1. Open **Pipelines → Datarunner → Edit → Variables**.
2. Add each variable from the table above, leaving **Keep this value secret** unchecked.
3. Leave queue-time overrides disabled, then save the variables and pipeline settings.
4. In Google Drive, grant the service account access to the Shared Drive or target folder as
   **Content manager**. Use the `client_email` from the service-account JSON.
5. Authorize this pipeline under the variable group's and secure file's **Pipeline permissions**.
6. Run the pipeline on `main` once these values, Drive permissions, and the updated YAML are in place.
   This publishes the builds to both destinations after verification and export succeed.

For `https://<user>.itch.io/<game>`, set `ITCH_PROJECT` to `<user>/<game>` without a URL scheme
or channel suffix. For a Drive URL such as `https://drive.google.com/drive/folders/<id>`, use only
`<id>`. Obtain the Shared Drive id from the Shared Drive's root URL and the folder id from the
intended destination folder's URL.

The Upload stage references `Jam-Release-Auth`; destination values come from the pipeline variables.
No credentials or destination values need to be committed to the repository.
