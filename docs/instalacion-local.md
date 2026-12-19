# Instalar LeavenOps en una computadora

El sistema queda en **una sola computadora con Windows**.
Se abre en el navegador: **http://localhost:8090**
No se puede abrir desde otros equipos ni desde internet.

Todo corre en Docker. No necesitas .NET ni Node.

---

## Qué necesita la computadora

- Windows 10 u 11 de 64 bits, actualizado.
- 8 GB de RAM (mínimo 4 GB).
- 15 GB libres. Mejor si el disco es SSD.
- Virtualización activada.

**Revisar la virtualización:** abre el Administrador de tareas → Rendimiento → CPU.
Debe decir "Virtualización: Habilitado". Si no, se activa en el BIOS.

---

## Parte 1. Instalar los programas

1. Instala **Git** desde https://git-scm.com/download/win. Deja todas las opciones como vienen.
2. Instala **Docker Desktop** desde https://www.docker.com. Deja marcada la opción **WSL 2**.
3. Reinicia si lo pide.
4. Abre Docker Desktop. Espera a que diga **Engine running**.

---

## Parte 2. Descargar e instalar

1. Abre PowerShell.
2. Corre esto (cambia `TU-USUARIO` por el dueño del repositorio en GitHub):

```powershell
git clone https://github.com/TU-USUARIO/leavenops.git "$HOME\leavenops-codigo"
```

3. Abre la carpeta `C:\Users\TU-USUARIO\leavenops-codigo\ops\local`.
4. Doble clic a **Instalar**.
   Si Windows avisa que protegió tu PC: **Más información → Ejecutar de todas formas**.
5. Contesta: nombre del negocio, tu nombre, tu correo y una contraseña de 12 letras o más.
6. Espera el mensaje verde **Listo**. La primera vez puede tardar 10 minutos o más.
7. Abre **http://localhost:8090** y entra con tu correo.

Guarda bien la contraseña. No queda escrita en ningún archivo.

Quedan dos carpetas. No borres ninguna:

- `leavenops-codigo`: el código descargado. Sirve para actualizar.
- `LeavenOps`: el sistema instalado.

---

## Parte 3. Que arranque solo

1. Abre Docker Desktop → **Settings** → **General**.
2. Marca **Start Docker Desktop when you sign in**.
3. Clic en **Apply**.

Al prender la computadora e iniciar sesión, espera 1 o 2 minutos y abre la página.

---

## Parte 4. Respaldos (no te saltes esta parte)

**Respaldo a mano:** en `C:\Users\TU-USUARIO\LeavenOps`, doble clic a **Respaldar**.
Se guarda en `C:\Users\TU-USUARIO\LeavenOps-Respaldos`.

**Respaldo automático:**

1. Abre PowerShell.
2. Corre esto (cambia la carpeta de OneDrive por la tuya; debe existir):

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\programar-respaldo.ps1" -Hora 21:00 -CopiarA "$HOME\OneDrive\Respaldos"
```

- Corre diario a las 9 de la noche. Si la computadora estaba apagada, corre al prenderla.
- Necesita Docker Desktop abierto.
- Guarda 14 días.
- `-CopiarA` también puede ser una USB o una carpeta de Google Drive.

**Importante:** sin la segunda copia, si se daña el disco pierdes todo.
La copia **no va cifrada**: lleva ventas, gastos y usuarios. No compartas esa carpeta.

Una vez por semana revisa que haya una carpeta nueva con la fecha.

---

## Parte 5. Probar o restaurar un respaldo

**Probar** (no cambia tus datos). Cambia la fecha por la de tu carpeta:

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\restaurar.ps1" -Respaldo "$HOME\LeavenOps-Respaldos\2027-01-15_210000"
```

Debe decir **El respaldo sirve**. Hazlo una vez al mes.

**Restaurar de verdad** (reemplaza los datos de hoy): lo mismo, con `-Aplicar` al final.
Te pide escribir `RESTAURAR` y antes respalda lo que hay.

**Si se descompuso la computadora:** haz la Parte 2 en otra, copia ahí la carpeta del respaldo y restaura con `-Aplicar`.
Entras con el correo y la contraseña de **antes**, porque los usuarios vienen en el respaldo.

---

## Parte 6. Actualizar

1. Abre la carpeta `leavenops-codigo\ops\local`.
2. Doble clic a **Actualizar**.

Descarga la versión nueva, respalda y actualiza. Tus datos se conservan y no vuelve a pedir contraseña.

---

## Apagar

Apaga la computadora normal. No hay que hacer nada antes.

## Nunca hagas esto

- `docker compose down -v` → borra todos los datos.
- En Docker Desktop: **Reset to factory defaults**, **Clean / Purge data** o borrar los volúmenes `leavenops_local` → borra todos los datos.

---

## Si algo falla

| Qué pasa | Qué hacer |
|---|---|
| "Docker Desktop no está abierto" | Ábrelo, espera **Engine running** e intenta otra vez. |
| La página no abre | Espera 2 minutos. Luego reinicia la computadora. |
| Sigue sin abrir | Corre `docker logs leavenops_local-api-1` y manda lo que salga. |
| Dice que el puerto está ocupado | En `LeavenOps\installation.settings` cambia `LOCAL_PORT=8090` por `8095`. Dale doble clic a **Instalar** otra vez. |

---

## Catálogo inicial (opcional)

El sistema empieza vacío. Para cargar ingredientes y proveedores la primera vez:
antes de instalar, pon un archivo `catalog.json` en la carpeta `ops\local\catalogo`.
El formato está en `docs/seed-catalog.example.json` del proyecto.

---

## Sin internet en esa computadora (opcional)

1. En tu PC de desarrollo corre `powershell -ExecutionPolicy Bypass -File ops\local\empaquetar.ps1`.
2. Copia por USB el .zip de la carpeta `paquete` y extráelo.
3. Doble clic a **Instalar**. Para actualizar, repite con un paquete nuevo.
