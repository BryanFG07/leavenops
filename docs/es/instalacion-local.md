# Instalar LeavenOps en una computadora

El sistema queda en **una sola computadora con Windows**.
Se abre en el navegador: **http://localhost:8090**
No se puede abrir desde otros equipos ni desde internet.

La app siempre corre en Docker. Al instalar eliges dónde guardar los datos:

| Opción | Dónde quedan los datos | Conviene para |
|---|---|---|
| **1. PostgreSQL de Windows** (recomendada) | En PostgreSQL, instalado como programa normal, y los comprobantes en la carpeta `LeavenOps-Datos` | El uso diario. Si Docker falla o se resetea, los datos siguen ahí. |
| **2. Dentro de Docker** | Todo dentro de Docker | Probar rápido. No hay que instalar PostgreSQL, pero un reset de Docker borra los datos que no estén respaldados. |

No necesitas .NET ni Node.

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

### PostgreSQL (solo para la opción 1)

1. Entra a https://www.postgresql.org/download/windows/ y da clic en **Download the installer**.
2. Descarga la versión **16 o más nueva** para Windows x86-64.
3. Abre el instalador. En casi todo da **Next**.
4. En **Select Components**, quita la marca de **Stack Builder**. Lo demás déjalo marcado.
5. En **Password**, escribe una contraseña para el usuario `postgres`.
   **Guárdala en un lugar seguro.** El instalador de LeavenOps te la pide una vez.
6. En **Port**, escribe **5433**.
7. Al terminar, si te ofrece abrir Stack Builder, quita la marca y da **Finish**.

PostgreSQL arranca solo cada vez que prendes la computadora.

---

## Parte 2. Descargar e instalar

1. Abre PowerShell.
2. Corre esto:

```powershell
git clone https://github.com/BryanFG07/leavenops.git "$HOME\leavenops-codigo"
```

3. Abre la carpeta `C:\Users\TU-USUARIO\leavenops-codigo\ops\local`.
4. Doble clic a **Instalar**.
   Si Windows avisa que protegió tu PC: **Más información → Ejecutar de todas formas**.
5. Elige dónde guardar los datos: escribe **1** (PostgreSQL de Windows) o **2** (dentro de Docker).
6. Contesta:
   - Solo opción 1: el puerto de PostgreSQL. Da **Enter** si pusiste 5433.
   - Nombre del negocio, tu nombre y tu correo.
   - Una contraseña de 12 letras o más. Con ella entras al sistema.
   - Solo opción 1: la contraseña de `postgres` (Parte 1, paso 5). No se guarda.
7. Solo opción 1: si Windows pide permiso para reiniciar PostgreSQL, acepta.
   Es para que solo esta computadora pueda entrar a la base.
8. Espera el mensaje verde **Listo**. La primera vez puede tardar 10 minutos o más.
9. Abre **http://localhost:8090** y entra con tu correo.

Guarda bien tu contraseña. No queda escrita en ningún archivo.

Quedan estas carpetas. No borres ninguna:

- `leavenops-codigo`: el código descargado. Sirve para actualizar.
- `LeavenOps`: el sistema instalado y su configuración.
- `LeavenOps-Datos` (solo opción 1): los comprobantes.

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
2. Corre esto. Cambia la carpeta por la tuya de Google Drive o de OneDrive; debe existir:

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\LeavenOps\programar-respaldo.ps1" -Hora 21:00 -CopiarA "G:\Mi unidad\Respaldos LeavenOps"
```

- Corre diario a las 9 de la noche. Si la computadora estaba apagada, corre al prenderla.
- Con la opción 1 funciona aunque Docker esté cerrado. Con la opción 2 necesita Docker Desktop abierto.
- Guarda 14 días.
- `-CopiarA` también puede ser una USB.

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

**Si se descompuso la computadora:** haz las Partes 1 y 2 en otra, copia ahí la carpeta del respaldo y restaura con `-Aplicar`.
Entras con el correo y la contraseña de **antes**, porque los usuarios vienen en el respaldo.

---

## Parte 6. Actualizar

1. Abre la carpeta `leavenops-codigo\ops\local`.
2. Doble clic a **Actualizar**.

Descarga la versión nueva, respalda y actualiza. Tus datos se conservan y no vuelve a pedir contraseñas.

---

## Si Docker falla

**Opción 1:** tus datos están fuera de Docker. Puedes reinstalar Docker o usar **Reset to factory defaults**.

1. Deja Docker Desktop abierto, en **Engine running**.
2. En `leavenops-codigo\ops\local`, doble clic a **Instalar**.
3. Espera el mensaje verde **Listo**.

Tus datos y comprobantes siguen ahí. No hay que restaurar nada.

**Opción 2:** un reset de Docker borra los datos. Antes de resetear, haz un respaldo (Parte 4).
Después instala otra vez (Parte 2) y restaura el respaldo con `-Aplicar` (Parte 5).

---

## Apagar

Apaga la computadora normal. No hay que hacer nada antes.

## Nunca hagas esto

- Borrar `LeavenOps\installation.settings` → el sistema ya no puede entrar a su base.
- Opción 1: desinstalar PostgreSQL → borra todos los datos. Borrar `LeavenOps-Datos` → borra los comprobantes.
- Opción 2: `docker compose down -v`, **Reset to factory defaults**, **Clean / Purge data** o borrar los volúmenes `leavenops_local` → borra todos los datos.

---

## Si algo falla

| Qué pasa | Qué hacer |
|---|---|
| "Docker Desktop no está abierto" | Ábrelo, espera **Engine running** e intenta otra vez. |
| "No encontré PostgreSQL" | Haz la parte de PostgreSQL de la Parte 1. |
| "PostgreSQL no responde en el puerto" | Revisa el puerto que pusiste al instalar PostgreSQL y escríbelo cuando te lo pregunte. |
| "La contraseña de postgres no es correcta" | Escribe la de la Parte 1, paso 5. |
| La página no abre | Espera 2 minutos. Luego reinicia la computadora. |
| Sigue sin abrir | Corre `docker logs leavenops_local-api-1` y manda lo que salga. |
| Dice que el puerto está ocupado | En `LeavenOps\installation.settings` cambia `LOCAL_PORT=8090` por `8095`. Dale doble clic a **Instalar** otra vez. |

---

## Pasar de Docker a PostgreSQL de Windows

Las instalaciones de antes usan la opción 2 y siguen funcionando igual.
Para pasar tus datos a la opción 1:

1. En `C:\Users\TU-USUARIO\LeavenOps`, doble clic a **Respaldar**. Anota el nombre de la carpeta nueva.
2. Apaga la versión anterior. En PowerShell:

```powershell
docker compose -p leavenops_local stop
```

3. Cambia el nombre de la carpeta `LeavenOps` a `LeavenOps-anterior`.
4. Haz la parte de PostgreSQL de la Parte 1 y la Parte 2 con la opción **1**. Cuando pregunte si ya respaldaste, escribe `SI`.
5. Restaura tu respaldo con `-Aplicar` (Parte 5). Está en `LeavenOps-Respaldos`.

Los datos viejos se quedan en Docker sin cambios, por si acaso.

---

## Catálogo inicial (opcional)

El sistema empieza vacío. Para cargar ingredientes y proveedores la primera vez:
antes de instalar, pon un archivo `catalog.json` en la carpeta `ops\local\catalogo`.
El formato está en `docs/seed-catalog.example.json` del proyecto.

---

## Sin internet en esa computadora (opcional)

1. En tu PC de desarrollo corre `powershell -ExecutionPolicy Bypass -File ops\local\empaquetar.ps1`.
2. Copia por USB el .zip de la carpeta `paquete` y extráelo. Con la opción 1, copia también el instalador de PostgreSQL.
3. Haz la Parte 1 y luego doble clic a **Instalar**. Para actualizar, repite con un paquete nuevo.
