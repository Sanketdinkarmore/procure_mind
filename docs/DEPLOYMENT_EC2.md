# ProcureMind AI — Step-by-step deploy (EC2 or Azure VM + DuckDNS + Docker + nginx + TLS)

This guide recreates the whole stack on one Linux virtual machine, the same way you
deployed NextUp. It uses no Terraform, ECS or Kubernetes.

The only cloud-specific parts are step 2 (create the machine) and the firewall. Every
later step is identical on AWS EC2 and on an Azure virtual machine.

## What you get

```
Browser
  → https://<name>.duckdns.org           host nginx on :443 (certbot TLS)
       → 127.0.0.1:8080                  web container (nginx + React build)
            /            → React single-page app
            /api/...     → api container :8080
            /health      → api container :8080
  api → sqlserver:1433, minio:9000        Docker network only (not reachable from the internet)
```

| Compose service | Role | Public? |
| --- | --- | --- |
| `web` | React build served by nginx, proxies `/api`, `/health`, `/swagger` | Via host nginx |
| `api` | ASP.NET Core .NET 10 API, runs migrations and seeds | No |
| `sqlserver` | SQL Server 2022 | No |
| `minio` | Document storage (S3-compatible) | No (loopback only) |

Docker names the containers `<folder>-<service>-1`, so on the server they are
`procure_mind-web-1`, `procure_mind-api-1`, `procure_mind-sqlserver-1` and
`procure_mind-minio-1`. Use the service name with `docker compose`.

### Difference from the NextUp doc

- One React + one .NET app. There is no worker or separate AI container: the AI
  extraction queue runs inside the API process.
- The `web` container already proxies `/api` to the API. The host nginx only adds TLS
  and sends everything to port 8080. You do not need two `location` blocks.
- Documents go to MinIO, not the API container, so rebuilds never lose files.
- The database is SQL Server, not PostgreSQL.

## Step 0 — What you need

- The GitHub repository `Sanketdinkarmore/procure_mind` with this code pushed to `main`.
- A DuckDNS account and one subdomain.
- Grep for your AI keys in the local `.env` (`AI__Groq__ApiKey`, `AI__Gemini__ApiKey`).
  Copy the values when you fill in the server `.env.prod`. Never paste them into git or chat.

> **DuckDNS name:** DuckDNS gives one label, not a path with dots.
> `procuremind.ai.duckdns.org` is **not** possible. Use `procuremind-ai.duckdns.org`.
> The examples below use `procuremind-ai`. Use the same name in `.env.prod`,
> `FRONTEND_BASE_URL` and the nginx `server_name`.

## Step 1 — Push the code

The repository on GitHub holds only one old commit. Deploy from git, so a later push
can be redeployed on the server.

```bash
git add -A
git commit -m "ProcureMind AI full application"
git push -u origin main
```

Check that `.env` and `.env.prod.local` did not go in (`git status --short` must not
list them). They are in `.gitignore`.

The unused files are already gone: the run logs, the loose preview screenshots and the
2.1 MB `hero-scene.png` were deleted. The screenshots used by the README live in
`docs/images/`. Never commit: `.env`, `.env.prod`, `.env.prod.local`, `*.pem`, and the
local planning notes `docs/PRD.md` and `docs/writing-block.md` (both git-ignored).

## Step 2 — Create the machine

### AWS EC2 (console)

| Setting | Value |
| --- | --- |
| Region | one region, keep it, e.g. `ap-south-1` |
| AMI | Ubuntu Server 24.04 LTS |
| Type | `t3.medium` (4 GB) minimum — add swap in step 3. `t3.large` (8 GB) builds faster |
| Storage | 30 GB gp3 |
| Key pair | create one, download the `.pem` |
| Security group inbound | 22 TCP from your IP; 80, 443 TCP from `0.0.0.0/0` |
| Elastic IP | allocate and associate (keeps DuckDNS valid after stop/start) |

Do **not** open 1433, 8080, 9000 or 9001.

### Azure virtual machine (portal)

An Azure VM is the same thing as an EC2 instance: a Linux computer you reach over SSH.
Only the console and the words differ.

| AWS words | Azure words |
| --- | --- |
| Region | Region (same idea) |
| Instance | **Virtual machine** |
| AMI Ubuntu 24.04 | Image: **Ubuntu Server 24.04 LTS - x64 Gen2** |
| Instance type `t3.medium` | Size **B2ms** (2 vCPU, 8 GB) |
| EBS volume | **OS disk** (Standard SSD, 64 GB) |
| Elastic IP | **Public IP** with **Static** assignment |
| Security group | **Network security group (NSG)** |
| Key pair `.pem` | **SSH public key**, downloaded as a `.pem` file |
| SSH user `ubuntu` | SSH user `azureuser` (the name you type at creation) |
| Billing / credits | **Subscription** + credit |
| (nothing) | **Resource group**: a folder that holds all your Azure objects |

**Portal walkthrough.** Portal home → **Create a resource** → **Virtual machine**:

1. **Basics**
   - Subscription: the one with your credit.
   - Resource group: **Create new** → `procuremind-rg`.
   - Virtual machine name: `procuremind-vm`.
   - Region: one near you, e.g. **Central India**. Keep the same region for everything.
   - Availability options: **No infrastructure redundancy required**.
   - Security type: **Standard** (Trusted launch is fine too).
   - Image: **Ubuntu Server 24.04 LTS - x64 Gen2**.
   - Size: click **See all sizes**, search `B2ms` (2 vCPU, 8 GiB) and select it. If your
     subscription does not list B2ms, use **D2as_v5** or **D2s_v3** (also 2 vCPU, 8 GiB).
   - Authentication type: **SSH public key**.
   - Username: `azureuser`.
   - SSH public key source: **Generate new key pair**.
   - Key pair name: `procuremind-key`. Click **Download private key and create resource**.
     Save the `.pem` file. You cannot download it twice.
   - Public inbound ports: **Allow selected ports** → **SSH (22)**, **HTTP (80)**, **HTTPS (443)**.
2. **Disks**
   - OS disk type: **Standard SSD**, size **64 GB**.
   - "Delete with VM": **off** if you want the disk (database) to survive a VM delete.
3. **Networking**
   - Virtual network and subnet: keep the defaults (`procuremind-vm-vnet`, `default`).
   - Public IP: **Create new**, SKU **Standard**, assignment **Static**. This is the Azure
     Elastic IP. A dynamic address can change and break DuckDNS.
   - NIC network security group: **Basic** (Azure creates an NSG with rules for 22/80/443).
4. **Management / Monitoring / Advanced**: change nothing. Boot diagnostics is fine.
5. **Review + create** → **Create**. Wait ~2 minutes.
6. Open the VM → **Overview** → copy **Public IP address**.

**Fix the SSH rule.** The portal often opens port 22 to *Any*. Open the VM →
**Networking** (or search **Network security groups** → your NSG → **Inbound rules**) and
edit the SSH rule: Source = **My IP**. Keep 80 and 443 open to **Any**.

**Connect with MobaXterm** (same tool as on EC2):

1. **Session** → **SSH**.
2. Remote host: the **Public IP** from the portal.
3. **Specify username**: `azureuser`.
4. **Advanced SSH settings** tab → tick **Use private key** → choose the `.pem` you
   downloaded (MobaXterm accepts `.pem` directly).
5. **OK**, then double-click the session. Accept the host key on first connect.

Or from the portal: **Connect** → **SSH** → copy the `ssh` command.

Command line, for reference:

```bash
ssh -i /path/to/procuremind-key.pem azureuser@<PUBLIC_IP>
```

Notes:

- Azure's 12-month free VM is `B1s` (1 vCPU, 1 GB). SQL Server needs 2 GB by itself, so
  `B1s` cannot run this stack. Spend the credit on `B2ms`/`D2s_v3` instead.
- **Stop** the VM in the portal (button **Stop**, which deallocates) when you are not
  demoing. Compute billing stops. The disk still bills a few dollars a month, and the
  static public IP stays with you, so DuckDNS keeps working. Press **Start** again and
  the stack comes back on its own (`restart: unless-stopped`).
- Do not press **Delete**. It removes the VM and, depending on the disk setting, the data.

Everything after this point in the guide is identical to AWS: the VM is a plain Ubuntu
machine and you work inside it through MobaXterm.

## Step 3 — Base packages, Docker, swap

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y ca-certificates curl git nginx certbot python3-certbot-nginx

sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null
sudo apt update
sudo apt install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker $USER
```

Add swap (the .NET build and SQL Server are memory hungry):

```bash
sudo fallocate -l 4G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
free -h
```

Log out, log in again, then check:

```bash
docker version && docker compose version
```

## Step 4 — DuckDNS

1. Sign in at <https://www.duckdns.org>.
2. Create subdomain `procuremindai` and set its IP to the Elastic IP / static IP.
3. Auto-update from the server:

```bash
mkdir -p ~/duckdns
cat > ~/duckdns/duck.sh <<'EOF'
#!/bin/bash
echo url="https://www.duckdns.org/update?domains=procuremind-ai&token=YOUR_DUCKDNS_TOKEN&ip=" | curl -k -o ~/duckdns/duck.log -K -
EOF
chmod +x ~/duckdns/duck.sh
~/duckdns/duck.sh && cat ~/duckdns/duck.log     # expect: OK

crontab -l 2>/dev/null | { cat; echo "*/5 * * * * ~/duckdns/duck.sh >/dev/null 2>&1"; } | crontab -
```

Check DNS before you continue (must print the public IP):

```bash
getent hosts procuremind-ai.duckdns.org
```

## Step 5 — Clone and create the production environment file

```bash
cd ~
git clone https://github.com/Sanketdinkarmore/procure_mind.git
cd ~/procure_mind
git check-ignore -v .env.prod      # must print a match (rules exist in .gitignore)
```

The folder name `procure_mind` becomes the Compose project name. So the services are
`api`, `web`, `sqlserver` and `minio`, and Docker names the containers
`procure_mind-api-1`, `procure_mind-web-1` and so on. Always use the **service** name with
`docker compose` (for example `docker compose ... logs api`). A plain
`docker logs procuremind-api` fails, because the production compose file sets no
`container_name`.

Generate three secrets and keep the output:

```bash
openssl rand -hex 32     # JWT_SIGNING_KEY
openssl rand -hex 24     # S3_ACCESS_KEY_ID
openssl rand -hex 24     # S3_SECRET_ACCESS_KEY
```

Create `~/procure_mind/.env.prod` (never commit it — `.env.*` is git-ignored):

```bash
nano .env.prod
```

```bash
# --- required -------------------------------------------------------------
MSSQL_SA_PASSWORD=Str0ng-SqlPassw0rd-2026
JWT_SIGNING_KEY=<paste openssl output 1>
ADMIN_EMAIL=you@example.com
ADMIN_PASSWORD=Your-Strong-Admin-Pass-2026
S3_ACCESS_KEY_ID=<paste openssl output 2>
S3_SECRET_ACCESS_KEY=<paste openssl output 3>

# --- stack ---------------------------------------------------------------
S3_BUCKET=procuremind
S3_REGION=us-east-1
WEB_PORT=8080
FRONTEND_BASE_URL=https://procuremind-ai.duckdns.org

# --- optional AI providers (at least one for AI features) ----------------
AI__PrimaryProvider=Groq
AI__Groq__ApiKey=<your Groq key>
AI__Gemini__ApiKey=<your Gemini key>

# --- demo data for the recruiter walkthrough ----------------------------
SEED_DEMO_DATA=true
DEMO_DATA_PASSWORD=Demo-Pass-2026
```

Rules:

- `MSSQL_SA_PASSWORD` must be 8+ characters with upper case, lower case, a digit and a
  symbol. SQL Server refuses to start otherwise.
- `ADMIN_EMAIL` / `ADMIN_PASSWORD` create the first administrator on first start.
- `SEED_DEMO_DATA=true` adds the demo vendors, RFQs, POs and invoices that
  `docs/DEMO_GUIDE.md` walks through. Set it to `false` if you want an empty tenant.

Lock the file down:

```bash
chmod 600 .env.prod
git check-ignore -v .env.prod      # must print a match
```

## Step 6 — First start

```bash
cd ~/procure_mind
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
```

The first build takes 10–30 minutes on a 4 GB machine. Watch it:

```bash
cd ~/procure_mind
docker compose -f docker-compose.prod.yml --env-file .env.prod ps
docker compose -f docker-compose.prod.yml --env-file .env.prod logs api --tail 50
curl -s http://127.0.0.1:8080/health        # {"status":"Healthy",...}
curl -sI http://127.0.0.1:8080/ | head -3   # 200 from the web container
```

If you forget `--env-file .env.prod`, Compose stops with `set MSSQL_SA_PASSWORD` and
similar errors. If `sqlserver` never becomes healthy and its log shows
`Login failed for user 'sa'`, an old data volume holds a different password (see
Troubleshooting). The `curl` on port 8080 only works because `.env.prod` sets
`WEB_PORT=8080`. If you advance `WEB_PORT`, change the nginx port too.

If the API container restarts in a loop, read its log: the usual causes are a weak
`MSSQL_SA_PASSWORD`, a `JWT_SIGNING_KEY` shorter than 32 characters, or SQL Server not
ready yet (it retries on the next start).

## Step 7 — Host nginx and HTTPS

Create `/etc/nginx/sites-available/procuremind`:

```bash
sudo nano /etc/nginx/sites-available/procuremind
```

```nginx
server {
    listen 80;
    server_name procuremind-ai.duckdns.org;

    # Invoice and quotation uploads are capped at 25 MB in the API.
    client_max_body_size 30m;

    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        # AI extraction answers can take a while.
        proxy_read_timeout 180s;
    }
}
```

Enable it:

```bash
sudo ln -sf /etc/nginx/sites-available/procuremind /etc/nginx/sites-enabled/procuremind
sudo rm -f /etc/nginx/sites-enabled/default
sudo nginx -t && sudo systemctl reload nginx
```

TLS (choose the HTTP → HTTPS redirect when certbot asks):

```bash
sudo certbot --nginx -d procuremind-ai.duckdns.org
sudo certbot renew --dry-run
```

## Step 8 — Verify the live site

```bash
curl -s https://procuremind-ai.duckdns.org/health
curl -sI https://procuremind-ai.duckdns.org/ | head -3

ADMIN_EMAIL='<ADMIN_EMAIL from .env.prod>' \
ADMIN_PASSWORD='<ADMIN_PASSWORD from .env.prod>' \
BASE_URL=https://procuremind-ai.duckdns.org \
./scripts/smoke-prod.sh
```

Run it from the repository root; it needs `bash`, `curl` and `grep`. Pass `ADMIN_EMAIL`
as well as `ADMIN_PASSWORD`: the script defaults to `admin@procuremind.local`, and
sign-in fails if `.env.prod` uses another address.

`smoke-prod.sh` checks `/health`, admin sign-in, the spending report totals and a
purchase-order PDF. It expects the demo dataset; with `SEED_DEMO_DATA=false`, pass
`EXPECT_ORDERED`, `EXPECT_BILLED`, `EXPECT_PAID` and `EXPECT_OUTSTANDING` instead, or
skip that step.

Then in the browser: sign in, open a purchase order, upload an invoice, download its
PDF, and ask the assistant a question. Each of these crosses a different container.

## Step 9 — Redeploy after a code change

```bash
cd ~/procure_mind
git pull
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
docker image prune -f
```

Optional CI/CD (same shape as NextUp): a GitHub Actions job that runs
`git fetch && git reset --hard origin/main && docker compose ... up -d --build` over SSH
after CI passes. It needs the repository secrets `EC2_HOST`, `EC2_USER`, `EC2_SSH_KEY`.
Ask and I will add `.github/workflows/deploy.yml`.

## Step 10 — Cost and housekeeping

Approximate, ap-south-1 / Southeast Asia, on-demand, September 2026 prices — check the
console for your region:

| Item | Roughly per month |
| --- | --- |
| `t3.medium` running 24/7 | $30–35 |
| Azure `B2ms` running 24/7 | $60–70 |
| 30–64 GB SSD | $2–4 |
| Elastic IP / static public IP | $3–4 |

- With credits, a two-week demo is cheap. Stop (deallocate) the VM when you are not
  showing it, but keep the Elastic IP / static IP so DNS stays correct.
- Disk and the Docker volumes (SQL Server data, MinIO documents) survive a stop/start.
- Backups: see `docs/DEPLOYMENT.md` section 3.

## Troubleshooting

| Symptom | Cause and fix |
| --- | --- |
| Site loads, every API call fails with 502 | API container down. `docker compose -f docker-compose.prod.yml --env-file .env.prod ps`, then `docker compose -f docker-compose.prod.yml --env-file .env.prod logs api --tail 100` |
| `no such container: procuremind-api` | The production stack has no fixed container names; use `docker compose ... logs api` (see step 6) |
| `sqlserver` stays `unhealthy`, its log says `Login failed for user 'sa'` | The data volume was first created with a different `MSSQL_SA_PASSWORD`. Use the old password, or reset the volume with `docker compose -p <project> down -v` (this deletes the data) |
| Smoke test fails at sign-in | `ADMIN_EMAIL` was not passed, or it differs from `.env.prod` |
| `SQL Server must accept the EULA` | `ACCEPT_EULA` comes from the compose file; you are probably running `docker-compose.yml` instead of `docker-compose.prod.yml` |
| API exits at startup with a signing-key error | `JWT_SIGNING_KEY` missing or too short |
| Uploads succeed but downloads 500 | MinIO not healthy; check `S3_ACCESS_KEY_ID` / `S3_SECRET_ACCESS_KEY` |
| 413 on upload | `client_max_body_size` too small in the host nginx file |
| Certbot fails | port 80 closed in the security group / NSG, or DNS not yet the public IP |
| Build killed on a 4 GB machine | swap not enabled (step 3), or use `t3.large` / `D2s_v3` |
| Slow first page load | expected on a small instance; the API runs migrations and seeds on first start |
