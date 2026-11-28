# Instalador de Windows para RiserAddIn

Esta carpeta contiene el pipeline completo para compilar y empaquetar el instalador de Windows (`RiserAddIn-Setup-<versión>.exe`) con **Inno Setup 6**, incluyendo el plugin para **Autodesk Revit 2023–2027** y el servidor MCP autocontenido para **Antigravity**.

---

## 1. Instalación en la PC de un usuario final

1. Cierra **Autodesk Revit** si se encuentra abierto.
2. Descarga el archivo `RiserAddIn-Setup-<versión>.exe` desde la sección **Releases** de GitHub (o desde los artefactos del workflow).
3. Ejecuta el instalador y sigue el asistente: **Siguiente → Siguiente → Instalar**.
   - No requiere permisos de administrador (se instala en el perfil del usuario actual).
4. Al finalizar, puedes marcar la opción para abrir la guía rápida (`USER-GUIDE.txt`).
5. Abre Autodesk Revit (con un proyecto MEP) y reinicia Antigravity para que cargue el servidor MCP `riser-mep`.

---

## 2. Qué hace el instalador

- **Detecta automáticamente Autodesk Revit 2023–2027** en el equipo (Registro de Windows, `Program Files\Autodesk\Revit <Año>` y `%AppData%\Autodesk\Revit\Addins\<Año>`) y preselecciona las versiones encontradas, permitiendo también seleccionar versiones manualmente.
- **Instala el plugin de Revit** (`RiserAddIn.addin` y la carpeta `RiserAddIn\`) en `%AppData%\Autodesk\Revit\Addins\<Año>` para cada versión seleccionada.
- **Instala el servidor MCP autocontenido** (`RiserAddIn.McpServer.exe`, `win-x64` en un único ejecutable) en `%LocalAppData%\RiserAddIn\McpServer\`, sin requerir que el usuario instale .NET 8.
- **Configura automáticamente Antigravity** ejecutando `installer/scripts/configure-mcp.ps1`:
  - Registra la entrada `riser-mep` en `%UserProfile%\.gemini\config\mcp_config.json` (y en `%UserProfile%\.gemini\antigravity\mcp_config.json` si ya existe).
  - Preserva todos los demás servidores MCP y propiedades existentes, crea respaldo `.bak` antes de modificar y guarda el JSON en UTF-8 sin BOM.
  - Si un archivo existente contiene JSON inválido, lo respalda como `.invalid.<fecha>.bak` sin sobrescribirlo ni corromperlo.
  - Guarda un registro detallado en `%LocalAppData%\RiserAddIn\mcp-config.log`.
- **Registra un desinstalador limpio** en *Configuración de Windows → Aplicaciones instaladas → `RiserAddIn (Plugin Revit + MCP)`*, que elimina los archivos instalados y retira únicamente la entrada `riser-mep` de Antigravity.

---

## 3. Cómo generar el instalador localmente en Windows

### Requisitos previos
- Windows 10/11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/) y [.NET 10 SDK](https://dotnet.microsoft.com/) (además del targeting pack de .NET Framework 4.8 para Revit 2023/2024)
- [Inno Setup 6.3+](https://jrsoftware.org/isinfo.php) (requerido para `x64compatible`):
  ```powershell
  winget install JRSoftware.InnoSetup
  ```

### Compilar el instalador
Desde la raíz del repositorio en PowerShell:
```powershell
.\installer\build-installer.ps1 -Version 1.0.0
```

El instalador generado quedará en:
```text
installer\output\RiserAddIn-Setup-1.0.0.exe
```

Opciones útiles del script `build-installer.ps1`:
- `-SkipTests`: omite `dotnet test`.
- `-SkipInnoSetup`: solo compila y prepara `installer\staging\` sin ejecutar `ISCC.exe` (permite usar un subconjunto con `-RevitVersions 2025,2026`).
- `-FrameworkDependentMcp`: publica el servidor MCP dependiente de framework (más liviano, pero requiere .NET 8 Runtime en la PC destino).

---

## 4. Cómo generarlo automáticamente desde GitHub Actions

El workflow [`.github/workflows/release-installer.yml`](../.github/workflows/release-installer.yml) compila el instalador completo en `windows-latest` con dos modos de disparo:

1. **Ejecución manual (`workflow_dispatch`)**:
   - En GitHub → pestaña **Actions** → selecciona **Build Windows Installer** → clic en **Run workflow**, indica la versión (ej. `1.0.0`) y descarga el `.exe` desde **Artifacts**.
2. **Publicación automática por tag (`v*`)**:
   ```bash
   git tag v1.0.0
   git push origin v1.0.0
   ```
   Esto compila `RiserAddIn-Setup-1.0.0.exe`, lo sube como artefacto y publica automáticamente un **GitHub Release** con el instalador adjunto.
