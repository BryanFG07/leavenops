# Install LeavenOps on one computer

Spanish version: [es/instalacion-local.md](es/instalacion-local.md).

The system lives on **a single Windows computer**.
It opens in the browser at **http://localhost:8090**.
It cannot be opened from other devices or from the internet.

The app always runs in Docker. When installing, you choose where the data lives:

| Option | Where the data lives | Best for |
|---|---|---|
| **1. Windows PostgreSQL** (recommended) | In PostgreSQL, installed as a normal program, with receipts in the `LeavenOps-Datos` folder | Daily use. If Docker breaks or is reset, the data is still there. |
| **2. Inside Docker** | Everything inside Docker | A quick try. No PostgreSQL to install, but a Docker reset deletes any data not backed up. |

.NET and Node are not needed. The installer and the app speak Spanish.

---

## What the computer needs

- Windows 10 or 11, 64-bit, up to date.
- 8 GB of RAM (4 GB minimum).
- 15 GB free, preferably on an SSD.
- Virtualization turned on.

**To check virtualization:** open Task Manager → Performance → CPU.
It must say "Virtualization: Enabled". If not, turn it on in the BIOS.

---

## Part 1. Install the programs

1. Install **Git** from https://git-scm.com/download/win. Keep every default option.
2. Install **Docker Desktop** from https://www.docker.com. Keep the **WSL 2** option checked.
3. Restart if asked.
4. Open Docker Desktop and wait for **Engine running**.

### PostgreSQL (option 1 only)

1. Go to https://www.postgresql.org/download/windows/ and click **Download the installer**.
2. Download version **16 or newer** for Windows x86-64.
3. Open the installer. Click **Next** almost everywhere.
4. In **Select Components**, uncheck **Stack Builder**. Keep the rest checked.
5. In **Password**, type a password for the `postgres` user.
   **Keep it somewhere safe.** The LeavenOps installer asks for it once.
6. In **Port**, type **5433**.
7. At the end, if it offers to open Stack Builder, uncheck it and click **Finish**.

PostgreSQL starts by itself every time the computer is turned on.

---

## Part 2. Download and install

1. Open PowerShell.
2. Run:

```powershell
git clone https://github.com/BryanFG07/leavenops.git "$HOME\leavenops-codigo"
```

3. Open the folder `C:\Users\YOUR-USER\leavenops-codigo\ops\local`.
4. Double-click **Instalar**.
   If Windows says it protected your PC: **More info → Run anyway**.
5. Choose where the data lives: type **1** (Windows PostgreSQL) or **2** (inside Docker).
6. Answer:
   - Option 1 only: the PostgreSQL port. Press **Enter** if you used 5433.
   - Business name, your name and your email.
   - A password of 12 characters or more. You sign in with it.
   - Option 1 only: the `postgres` password (Part 1, step 5). It is not saved.
7. Option 1 only: if Windows asks for permission to restart PostgreSQL, accept.
   This makes the database reachable from this computer only.
8. Wait for the green **Listo** message. The first time may take 10 minutes or more.
9. Open **http://localhost:8090** and sign in with your email.

Keep your password safe. It is not written to any file.

These folders remain. Do not delete any of them:

- `leavenops-codigo`: the downloaded code, used for updates.
- `LeavenOps`: the installed system and its settings.
- `LeavenOps-Datos` (option 1 only): the receipts.

---

## Part 3. Start automatically

1. Open Docker Desktop → **Settings** → **General**.
2. Check **Start Docker Desktop when you sign in**.
3. Click **Apply**.

After turning the computer on and signing in, wait 1 or 2 minutes and open the page.

---

## Part 4. Backups (do not skip this part)

**Manual backup:** in `C:\Users\YOUR-USER\LeavenOps`, double-click **Respaldar**.
It is saved in `C:\Users\YOUR-USER\LeavenOps-Respaldos`.

**Automatic backup:**

1. Open PowerShell.
2. Run this, replacing the folder with your Google Drive or OneDrive one (it must exist):

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\programar-respaldo.ps1" -Hora 21:00 -CopiarA "G:\My Drive\LeavenOps backups"
```

- It runs every day at 9 pm. If the computer was off, it runs when it is turned on.
- With option 1 it works even when Docker is closed. With option 2 Docker Desktop must be open.
- It keeps 14 days.
- `-CopiarA` (copy to) can also be a USB drive.

**Important:** without the second copy, a damaged disk means losing everything.
The copy **is not encrypted**: it holds sales, expenses and users. Do not share that folder.

Once a week, check that there is a new folder with the date.

---

## Part 5. Test or restore a backup

**Test** (does not change your data). Use the date of your own folder:

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\restaurar.ps1" -Respaldo "$HOME\LeavenOps-Respaldos\2027-01-15_210000"
```

It must say **El respaldo sirve** (the backup works). Do it once a month.

**Restore for real** (replaces today's data): the same command with `-Aplicar` at the end.
It asks you to type `RESTAURAR` and backs up the current data first.

**If the computer breaks:** do Parts 1 and 2 on another one, copy the backup folder there and restore with `-Aplicar`.
Sign in with the **old** email and password, because users are part of the backup.

---

## Part 6. Update

1. Open the folder `leavenops-codigo\ops\local`.
2. Double-click **Actualizar**.

It downloads the new version, backs up and updates. Your data is kept and no password is asked again.

---

## If Docker breaks

**Option 1:** your data is outside Docker. You can reinstall Docker or use **Reset to factory defaults**.

1. Keep Docker Desktop open, in **Engine running**.
2. In `leavenops-codigo\ops\local`, double-click **Instalar**.
3. Wait for the green **Listo** message.

Your data and receipts are still there. Nothing has to be restored.

**Option 2:** a Docker reset deletes the data. Make a backup first (Part 4).
Then install again (Part 2) and restore the backup with `-Aplicar` (Part 5).

---

## Turning it off

Shut the computer down as usual. Nothing has to be done first.

## Never do this

- Delete `LeavenOps\installation.settings` → the system can no longer open its database.
- Option 1: uninstall PostgreSQL → deletes all the data. Delete `LeavenOps-Datos` → deletes the receipts.
- Option 2: `docker compose down -v`, **Reset to factory defaults**, **Clean / Purge data**, or deleting the `leavenops_local` volumes → deletes all the data.

---

## If something fails

| What happens | What to do |
|---|---|
| "Docker Desktop no está abierto" | Open it, wait for **Engine running** and try again. |
| "No encontré PostgreSQL" (PostgreSQL not found) | Do the PostgreSQL steps of Part 1. |
| "PostgreSQL no responde en el puerto" (no answer on the port) | Check the port chosen when installing PostgreSQL and type it when asked. |
| "La contraseña de postgres no es correcta" (wrong password) | Type the one from Part 1, step 5. |
| The page does not open | Wait 2 minutes. Then restart the computer. |
| It still does not open | Run `docker logs leavenops_local-api-1` and read or send the output. |
| It says the port is in use | In `LeavenOps\installation.settings` change `LOCAL_PORT=8090` to `8095`. Double-click **Instalar** again. |

---

## Move from Docker to Windows PostgreSQL

Earlier installations use option 2 and keep working as before.
To move your data to option 1:

1. In `C:\Users\YOUR-USER\LeavenOps`, double-click **Respaldar**. Write down the name of the new folder.
2. Stop the previous version. In PowerShell:

```powershell
docker compose -p leavenops_local stop
```

3. Rename the `LeavenOps` folder to `LeavenOps-anterior`.
4. Do the PostgreSQL steps of Part 1, then Part 2 with option **1**. When asked whether you made the backup, type `SI`.
5. Restore your backup with `-Aplicar` (Part 5). It is in `LeavenOps-Respaldos`.

The old data stays in Docker, unchanged, just in case.

---

## Initial catalog (optional)

The system starts empty. To load ingredients and suppliers the first time, put a `catalog.json` file in `ops\local\catalogo` before installing.
The format is in [seed-catalog.example.json](seed-catalog.example.json).

---

## No internet on that computer (optional)

1. On your development PC run `powershell -ExecutionPolicy Bypass -File ops\local\empaquetar.ps1`.
2. Copy the .zip from the `paquete` folder with a USB drive and extract it. With option 1, copy the PostgreSQL installer too.
3. Do Part 1, then double-click **Instalar**. To update, repeat with a new package.
