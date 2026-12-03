# Cloudflare Dynamic DNS

A small .NET app that keeps a Cloudflare "A" record pointed at your current public IPv4 address. It is built to run as a Docker container.

## How it works

On a timer (every 5 minutes by default), the app:

1. Looks up your public IPv4 address from [ipify](https://www.ipify.org/).
2. Does nothing if the address hasn't changed since the last check.
3. Otherwise fetches the DNS record from Cloudflare and, if its address is different, updates it.

Only the record's address and comment are changed. The record must already exist in Cloudflare.

## Cloudflare setup

1. [Create an API token](https://developers.cloudflare.com/fundamentals/api/get-started/create-token/) using the **Edit zone DNS** template, limited to the zone you want to update.
2. Copy the **Zone ID** from the zone's Overview page.
3. Make sure an "A" record exists for the name you want to keep updated.

## Configuration

| Variable         | Required | Description                                                                                                   |
| ---------------- | -------- | ------------------------------------------------------------------------------------------------------------- |
| `API_TOKEN`      | Yes      | Cloudflare API token with DNS edit permission for the zone.                                                   |
| `ZONE_ID`        | Yes      | The zone (domain) that contains the record.                                                                   |
| `RECORD_NAME`    | Yes      | The full record name, e.g. `home.example.com`.                                                                |
| `CHECK_INTERVAL` | No       | How often to check. Seconds (`300`), a suffix (`30s`, `5m`, `1h`) or `hh:mm:ss`. Default `5m`, minimum `30s`. |
| `CONFIG_PATH`    | No       | Path to a JSON config file (see below).                                                                       |

Any of these can instead be read from a file by adding `_FILE` to the name. This keeps the token out of the container's environment and `docker inspect`:

    docker run -d ... \
      -v /path/on/host/api_token:/run/secrets/api_token:ro \
      -e API_TOKEN_FILE=/run/secrets/api_token \
      cloudflare-dynamic-dns

The file must be readable by the container's non-root user (UID 1654).

Settings can also come from a JSON file, either at `CONFIG_PATH` or `config.json` next to the app. Environment variables override the file. See [config.example.json](src/CloudflareDynamicDns/config.example.json).

## Running with Docker Compose

[compose.yaml](compose.yaml) reads its settings from variables, so nothing secret lives in the file.

1. Create a `.env` file next to `compose.yaml` (it is ignored by git and Docker):
   ```sh
   API_TOKEN=your-token
   ZONE_ID=your-zone-id
   RECORD_NAME=home.example.com
   CHECK_INTERVAL=5m
   ```
2. Start it:
   ```sh
   docker compose up -d --build
   docker compose logs -f
   ```

## Running with Docker

```sh
docker build -t cloudflare-dynamic-dns .
docker run -d --name cloudflare-dynamic-dns --restart unless-stopped \
  -e API_TOKEN=your-token \
  -e ZONE_ID=your-zone-id \
  -e RECORD_NAME=home.example.com \
  cloudflare-dynamic-dns
```

## Commands

| Command  | What it does                                                                                                                                   |
| -------- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| _(none)_ | Checks now, then every `CHECK_INTERVAL` until stopped.                                                                                         |
| `--once` | Runs a single check and exits. Exit code 0 on success, 1 on failure. Use this with an external scheduler such as cron or a Kubernetes CronJob. |
| `auth`   | Checks that the API token is valid. Exit code 0 if valid, 1 if not.                                                                            |

For example: `docker run --rm -e API_TOKEN=... -e ZONE_ID=... -e RECORD_NAME=... cloudflare-dynamic-dns auth`

Configuration errors are reported at startup with exit code 1. In timer mode, a failed check is logged and retried on the next tick; the container keeps running. `docker stop` shuts it down cleanly.

## Running without Docker

Requires the .NET 10 SDK.

```sh
dotnet run --project src/CloudflareDynamicDns -- --once
```

Set the environment variables first, or create `src/CloudflareDynamicDns/config.json` from the example.
