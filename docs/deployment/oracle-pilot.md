# Oracle Cloud: single-VM pilot

This is a preparation and operating guide, not evidence that a public pilot has passed acceptance. The package has one API/worker and Caddy on Ubuntu 24.04 ARM64. The CLI remains available from the source checkout, outside the runtime image. The operator reports that Docker Engine and Compose work on the aarch64 VM; the `ubuntu` account uses `sudo docker` and is not in the Docker group. Review `docs/product/STATUS.md` and complete its remaining security and capacity checks before inviting users or uploading real data. The app's existing 8 GiB managed budget is not a filesystem quota.

## Manual prerequisites before first start

1. The operator reports that `framepack.duckdns.org` already has an A record pointing to `<vm-ip>`. Confirm the public DNS result before starting Caddy. Ensure the OCI public IP remains assigned after restart, or update DuckDNS whenever it changes. Do not put the DuckDNS token in Git, the image, Compose, logs or shell history; automatic DNS updates are not configured.
2. In OCI, check that the VM's VNIC/subnet uses the intended internet gateway, route table and public IPv4. Add **stateful ingress** rules to the applicable security list or NSG: TCP 80 and 443 from `0.0.0.0/0`; TCP 22 only from the administrator's current public IPv4 `/32`. Remove broader SSH ingress from all applicable security lists/NSGs; these rules are additive. Keep outbound DNS and HTTPS available for certificate issuance and allowed image downloads. Review IPv6 rules too if the VM has public IPv6. Keep an existing SSH session open while testing firewall changes.
3. Configure the Ubuntu host firewall as well. Determine the real active firewall first (`sudo ufw status verbose`, `sudo iptables -S`); OCI Ubuntu images may have pre-existing iptables rules. Permit TCP 80/443 and restrict 22 to the administrator's IP there. Docker-published ports can bypass UFW's normal filtering, so enforce the external boundary in OCI and verify effective host rules, not just UFW status. Do not blindly enable UFW or flush existing rules over SSH. See [Oracle security rules](https://docs.oracle.com/en-us/iaas/Content/Network/Concepts/securityrules.htm) and [Docker firewall guidance](https://docs.docker.com/engine/network/packet-filtering-firewalls/).
4. Decide who may use the pilot, test outbound isolation and privacy/retention, and obtain the user's agreement before storing real CSVs. HTTPS does not itself provide a private beta access gate.

## Transfer a reviewed release without copying SSH keys

The Windows machine needs SSH access as `ubuntu` and the private key stays on Windows. `git archive` includes **committed tracked files only**, so it will not include uncommitted changes or untracked deployment files. First have a reviewed commit containing this package available; creating that commit is a separate user decision. Inspect the source and destination before transfer. Do not send `.env`, merchant files or local data. Substitute a distinct release identifier for each release; the following uses `pilot-v1`.

**Windows PowerShell, repository root:**

```powershell
git status --short --untracked-files=all
New-Item -ItemType Directory -Force .artifacts | Out-Null
git archive --format=tar -o .artifacts/framepack-release.tar HEAD
ssh <user>@<vm-ip> 'mkdir -p ~/framepack/releases/pilot-v1'
scp .artifacts/framepack-release.tar <user>@<vm-ip>:~/framepack/releases/pilot-v1/source.tar
```

Use the local SSH agent or `ssh -i <local-key-path>` / `scp -i <local-key-path>` if needed. Verify the host key through a trusted channel. No repository credential or private SSH key is placed on the VM. `git archive HEAD` has no submodules; review any future submodule dependencies separately.

**Ubuntu VM:**

```bash
cd ~/framepack/releases/pilot-v1
tar -xf source.tar
rm source.tar
cp .env.example .env
chmod 600 .env
nano .env
```

Confirm `FRAMEPACK_DOMAIN=framepack.duckdns.org` without scheme, path or slash, and set `FRAMEPACK_VERSION=pilot-v1`. The exact origin is `https://framepack.duckdns.org` for CSRF. Change the release ID/version for every update. Compose uses `172.29.91.0/24` and Caddy `172.29.91.2`; if this overlaps a host/VCN/Docker network, choose an unused private subnet and update **both** the static Caddy IP and `CatalogZip__TrustedProxy` in `compose.yaml` together. Never expose port 8080 or enable unrestricted forwarded headers. Only Caddy is trusted to supply one hop of scheme and client IP; Caddy strips untrusted incoming forwarded-header values by default. See [Caddy proxy headers](https://caddyserver.com/docs/caddyfile/directives/reverse_proxy) and [ASP.NET Core proxy configuration](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

## Prepare data and start

**Ubuntu VM:**

```bash
sudo install -d -m 0700 -o 1654 -g 1654 /srv/framepack/data
sudo docker compose -p catalogzip --env-file .env config
uname -m
sudo docker compose -p catalogzip --env-file .env build
sudo docker compose -p catalogzip --env-file .env up -d --no-build
sudo docker compose -p catalogzip --env-file .env ps
sudo docker compose -p catalogzip --env-file .env logs --tail=100
```

`uname -m` should report `aarch64`. The application runs as UID/GID 1654 and writes to the host bind mount `/srv/framepack/data`: `metadata.sqlite` (including WAL), private artifacts and `keys/`. Keep the directory and host backups private. Do not change its ownership or put it under the webroot. Caddy's certificate state is in named volumes `catalogzip_caddy_data` and `catalogzip_caddy_config`. Every Compose command explicitly uses `-p catalogzip` so the project and volumes remain consistent across release directories even when `sudo` does not preserve shell environment variables. The app requires outbound access to Shopify's allowed CDN and DNS; do not use an internal-only Docker network. Review egress controls independently without breaking the existing connection-time destination checks.

## Verify and operate

**Ubuntu VM, current release directory:**

```bash
getent ahostsv4 "$(sed -n 's/^FRAMEPACK_DOMAIN=//p' .env)"
sudo docker compose -p catalogzip --env-file .env ps
sudo docker compose -p catalogzip --env-file .env logs --tail=100 app caddy
curl --fail --show-error --head "https://$(sed -n 's/^FRAMEPACK_DOMAIN=//p' .env)/"
curl --fail --show-error -i "https://$(sed -n 's/^FRAMEPACK_DOMAIN=//p' .env)/health"
curl --fail --show-error -i "https://$(sed -n 's/^FRAMEPACK_DOMAIN=//p' .env)/api/session"
sudo ls -la /srv/framepack/data
df -h /srv/framepack/data
```

Expect SPA HTML, `204` for health and session, and a `Secure; HttpOnly; SameSite=Lax` session cookie; do not copy that cookie to logs or reports. Verify from an external browser that HTTP redirects to HTTPS, the certificate is trusted, the SPA loads and a synthetic import works. No public plain-HTTP application mode exists. `health` only indicates the initialized process handles requests; it is not a disk/worker deep check. Look for failed certificate issuance, disk pressure and repeated cleanup failures in logs. Logs rotate at 3 × 10 MiB per container; Docker host logs and backups remain operator-managed. Avoid logging request headers, cookies or source URLs.

On restart, SQLite and keys persist; session cookies remain usable until their fixed expiry if their database row still exists. Eligible queued jobs are retained; interrupted downloading/packaging jobs fail with `JOB_INTERRUPTED` and do not resume. Startup and minute cleanup remove eligible orphan/expired files. Imports/results have one-hour retention, sessions 24 hours and content-free terminal metadata seven days. Backups are outside cleanup. No power-loss durability or forensic deletion guarantee is made.

## Upgrade and rollback

Transfer a new reviewed source archive to a new release directory. Copy the previous `.env` into that directory and change only `FRAMEPACK_VERSION` to a new unique value, keeping the domain. Use the same project name, `-p catalogzip`. Take the consistent backup below before an upgrade and check schema compatibility; an older binary cannot necessarily read a future upgraded database. Do not restore an old database casually: doing so rolls back sessions and jobs as well.

**Ubuntu VM, in the new release directory:**

```bash
sudo docker compose -p catalogzip --env-file .env config
sudo docker compose -p catalogzip --env-file .env build
sudo docker compose -p catalogzip --env-file .env up -d --no-build
sudo docker compose -p catalogzip --env-file .env ps
sudo docker compose -p catalogzip --env-file .env logs --tail=100
```

For rollback, return to the previous release directory and run `sudo docker compose -p catalogzip --env-file .env up -d --no-build`. Preserve the old tagged image locally and its release files; this uses the previous image and Caddyfile with the same data. If the database schema is incompatible, stop the app and restore the matching pre-upgrade backup first. Recheck HTTPS and the application after either operation.

## Consistent backup and restore

Stopping the app interrupts active work. Schedule a maintenance window, notify pilot users and use a private backup location with enough space; the archive contains private SQLite data, files and Data Protection keys. Never copy only a live SQLite database while WAL is active. This offline backup preserves the whole root together, including any WAL, while no app process writes it.

**Ubuntu VM, current release directory:**

```bash
if sudo docker compose -p catalogzip --env-file .env stop app &&
   sudo install -d -m 0700 /srv/framepack/backups &&
   sudo tar -C /srv/framepack/data -czf /srv/framepack/backups/framepack-$(date -u +%Y%m%dT%H%M%SZ).tar.gz .; then
  sudo docker compose -p catalogzip --env-file .env up -d --no-build app
else
  echo 'Backup failed; app remains stopped. Investigate before proceeding.'
fi
```

Confirm the backup command succeeded before restarting or deleting anything; securely copy the archive to protected off-VM storage, set a retention/deletion policy and periodically test a restore on an isolated machine. Caddy volumes are separate; preserve them with a protected volume backup if certificate/account continuity is required. Caddy can obtain new certificates if those volumes are lost, subject to CA limits.

To restore a selected archive, stop the app, retain the existing directory for recovery, and recreate the container so its bind mount points at the restored directory. Replace the archive path below with the actual trusted backup. This intentionally replaces current data; sessions/jobs created since the backup are lost. Startup reconciles expired and interrupted work.

**Ubuntu VM, current release directory:**

```bash
if [ -e /srv/framepack/data-before-restore ]; then
  echo 'Choose an unused name for the old data directory first.'
else
  sudo docker compose -p catalogzip --env-file .env stop app &&
  sudo mv /srv/framepack/data /srv/framepack/data-before-restore &&
  sudo install -d -m 0700 -o 1654 -g 1654 /srv/framepack/data &&
  sudo tar -C /srv/framepack/data -xzf /srv/framepack/backups/CHOSEN-BACKUP.tar.gz &&
  sudo chown -R 1654:1654 /srv/framepack/data &&
  sudo docker compose -p catalogzip --env-file .env up -d --no-build --force-recreate app &&
  sudo docker compose -p catalogzip --env-file .env logs --tail=100 app
fi
```

The `mv` must target a nonexistent `data-before-restore` path; inspect it first and choose another unique name if necessary. Retain and securely remove the old directory only after validating the restore. A normal `restart`, `stop`, `up`, or `down` retains the bind-mounted app data and named volumes. `sudo docker compose -p catalogzip down -v`, `sudo docker volume rm`, deleting `/srv/framepack/data`, and deleting backups are destructive; do not use them for routine updates. The app directory is not a named Docker volume and survives `down -v`, but Caddy certificate volumes do not.
