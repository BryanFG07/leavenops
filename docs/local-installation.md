# Install LeavenOps on one computer

Spanish version: [es/instalacion-local.md](es/instalacion-local.md).

The system lives on **a single Windows computer**.
It opens in the browser at **http://localhost:8090**.
It cannot be opened from other devices or from the internet.

Everything runs in Docker. .NET and Node are not needed. The installer and the app speak Spanish.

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
5. Answer the questions: business name, your name, your email and a password of 12 characters or more.
6. Wait for the green **Listo** message. The first time may take 10 minutes or more.
7. Open **http://localhost:8090** and sign in with your email.

Keep the password safe. It is not written to any file.

Two folders remain. Do not delete either:

- `leavenops-codigo`: the downloaded code, used for updates.
- `LeavenOps`: the installed system.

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
2. Run this, replacing the OneDrive folder with yours (it must exist):

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\programar-respaldo.ps1" -Hora 21:00 -CopiarA "$HOME\OneDrive\Respaldos"
```

- It runs every day at 9 pm. If the computer was off, it runs when it is turned on.
- Docker Desktop must be open.
- It keeps 14 days.
- `-CopiarA` (copy to) can also be a USB drive or a Google Drive folder.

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

**If the computer breaks:** do Part 2 on another one, copy the backup folder there and restore with `-Aplicar`.
Sign in with the **old** email and password, because users are part of the backup.

---

## Part 6. Update

1. Open the folder `leavenops-codigo\ops\local`.
2. Double-click **Actualizar**.

It downloads the new version, backs up and updates. Your data is kept and the password is not asked again.

---

## Turning it off

Shut the computer down as usual. Nothing has to be done first.

## Never do this

- `docker compose down -v` → deletes all the data.
- In Docker Desktop: **Reset to factory defaults**, **Clean / Purge data**, or deleting the `leavenops_local` volumes → deletes all the data.

---

## If something fails

| What happens | What to do |
|---|---|
| "Docker Desktop no está abierto" | Open it, wait for **Engine running** and try again. |
| The page does not open | Wait 2 minutes. Then restart the computer. |
| It still does not open | Run `docker logs leavenops_local-api-1` and read or send the output. |
| It says the port is in use | In `LeavenOps\installation.settings` change `LOCAL_PORT=8090` to `8095`. Double-click **Instalar** again. |

---

## Initial catalog (optional)

The system starts empty. To load ingredients and suppliers the first time, put a `catalog.json` file in `ops\local\catalogo` before installing.
The format is in [seed-catalog.example.json](seed-catalog.example.json).

---

## No internet on that computer (optional)

1. On your development PC run `powershell -ExecutionPolicy Bypass -File ops\local\empaquetar.ps1`.
2. Copy the .zip from the `paquete` folder with a USB drive and extract it.
3. Double-click **Instalar**. To update, repeat with a new package.
