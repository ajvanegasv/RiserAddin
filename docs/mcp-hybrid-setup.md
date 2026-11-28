# Guía de Configuración: Arquitectura Híbrida MCP + Plugin Revit (`RiserAddIn`)

Este documento detalla la arquitectura híbrida ("Cerebro en MCP, Manos en el Plugin"), las instrucciones de compilación y ejecución, los modos de conexión (en vivo y offline vía `--fixture`), y el **System Prompt / Criterio de Decisión** para el agente de IA.

> **Instalación recomendada para usuarios finales (Windows):** Si deseas instalar el plugin de Revit (2023–2027) y el servidor MCP sin compilar manualmente ni instalar .NET 8, utiliza el instalador de Windows (`RiserAddIn-Setup-<versión>.exe`). Consulta las instrucciones completas en [`installer/README.md`](../installer/README.md).

---

## 1. Arquitectura del Sistema

```
┌────────────────────────────────────────────────────────┐
│                      IA / LLM                          │
│          (Claude Desktop, Copilot, Cursor, CLI)        │
└──────────────────────────▲─────────────────────────────┘
                           │ MCP via stdio (JSON-RPC 2.0)
┌──────────────────────────▼─────────────────────────────┐
│             RiserAddIn.McpServer (.NET 8)              │
│  [Herramientas: inspect_mep_systems,                   │
│   get_system_topology, generate_riser]                 │
│                                                        │
│  ├── Modo --fixture: Directo a Core (Sin Revit)        │
│  └── Modo Live: IPC Client (NamedPipe)                 │
└──────────────────────────▲─────────────────────────────┘
                           │ NamedPipe IPC ("RiserAddIn_Bridge_Pipe")
┌──────────────────────────▼─────────────────────────────┐
│          RiserAddIn (Revit Process net48/net8.0)       │
│  ├── RevitBridgeServer (Hilo en background)            │
│  ├── AsyncRequestExternalEvent (Despacho a Hilo Revit) │
│  ├── RevitMepExtractor (Inspección / Extracción)       │
│  ├── GenerateRiserUseCase + SchematicLayoutEngine      │
│  └── RevitRiserDrawer (1 Transaction única en Revit)   │
└────────────────────────────────────────────────────────┘
```

- **Separación de responsabilidades:** El servidor MCP expone exclusivamente **herramientas semánticas de alto nivel** (`inspect_mep_systems`, `get_system_topology`, `generate_riser`). Jamás expone primitivas de dibujo de bajo nivel (`XYZ`, líneas crudas o manipulación manual del modelo de Revit).
- **Determinismo garantizado:** El cálculo geométrico 2D (`RiserDetector` + `SchematicLayoutEngine`) y la renderización en el modelo de Revit (`RevitRiserDrawer`) permanecen 100% bajo control del plugin dentro de una única `Transaction` atómica.

---

## 2. Compilación y Pruebas

### Compilación de la Solución
```bash
# Compilar servidor MCP
dotnet build RiserAddIn.McpServer/RiserAddIn.McpServer.csproj

# Compilar contratos compartidos
dotnet build RiserAddIn.Contracts/RiserAddIn.Contracts.csproj

# Ejecutar suite de pruebas unitarias (33 tests sin Revit API en Linux)
dotnet test tests/RiserAddIn.Tests/RiserAddIn.Tests.csproj

# Compilación multi-versión del Add-in de Revit
dotnet build RiserAddIn/RiserAddIn.csproj -c Release.R24   # Revit 2024 (net48)
dotnet build RiserAddIn/RiserAddIn.csproj -c Release.R25   # Revit 2025 (net8.0-windows)
```

---

## 3. Modos de Ejecución de `RiserAddIn.McpServer`

### Modo 1: Offline / Fixture (Desarrollo y Pruebas sin Revit)
Permite a la IA inspeccionar sistemas y calcular diagramas esquemáticos directamente sobre fixtures JSON locales sin requerir Autodesk Revit abierto.

```bash
dotnet run --project RiserAddIn.McpServer/RiserAddIn.McpServer.csproj -- --fixture tests/RiserAddIn.Tests/Fixtures/mep_system_sample.json
```

O utilizando la versión con quiebre de montante (*offset jog*):
```bash
dotnet run --project RiserAddIn.McpServer/RiserAddIn.McpServer.csproj -- --fixture tests/RiserAddIn.Tests/Fixtures/mep_system_with_offset.json
```

### Modo 2: En Vivo con Autodesk Revit (NamedPipe IPC)
Cuando no se pasa `--fixture`, el servidor MCP se conecta automáticamente a la sesión activa de Autodesk Revit a través del NamedPipe `RiserAddIn_Bridge_Pipe`.

```bash
dotnet run --project RiserAddIn.McpServer/RiserAddIn.McpServer.csproj
```

---

### Compilación y Publicación para Windows
Para generar el ejecutable nativo de Windows (`.exe`):
```bash
dotnet publish RiserAddIn.McpServer/RiserAddIn.McpServer.csproj -c Release -r win-x64 --self-contained false -o RiserAddIn.McpServer/bin/Release/win-x64/publish
```

---

## 4. Configuración en Clientes MCP (Antigravity / Claude Desktop / Cursor)

Agrega la configuración en `mcp_config.json` (en Antigravity) o `claude_desktop_config.json` (en Claude Desktop en `%APPDATA%\Claude\claude_desktop_config.json`):

### Opción A: Conexión con el ejecutable `.exe` (Recomendado en Windows):
```json
{
  "mcpServers": {
    "riser-mep": {
      "command": "C:\\ruta\\a\\RiserAddIn.McpServer\\bin\\Release\\win-x64\\publish\\RiserAddIn.McpServer.exe",
      "args": []
    }
  }
}
```

### Opción B: Conexión usando el DLL con `dotnet`:
```json
{
  "mcpServers": {
    "riser-mep": {
      "command": "dotnet",
      "args": [
        "C:\\ruta\\a\\RiserAddIn.McpServer\\bin\\Release\\net8.0\\RiserAddIn.McpServer.dll"
      ]
    }
  }
}
```

### Modo Fixture / Local (Linux / macOS / Windows):
```json
{
  "mcpServers": {
    "revit-riser-fixture": {
      "command": "dotnet",
      "args": [
        "/mnt/d/dev/RiserAddIn/RiserAddIn.McpServer/bin/Debug/net8.0/RiserAddIn.McpServer.dll",
        "--fixture",
        "/mnt/d/dev/RiserAddIn/tests/RiserAddIn.Tests/Fixtures/mep_system_sample.json"
      ]
    }
  }
}
```

---

## 5. System Prompt / Instrucciones de Criterio para la IA

Copia y pega este bloque en las instrucciones de sistema o contexto de tu agente de IA:

```markdown
# Rol: Asistente Experto en Modelado Hidráulico MEP y Generación de Risers 2D

Eres un asistente técnico especializado en instalaciones hidráulicas y sanitarias (MEP) trabajando con Autodesk Revit mediante el servidor MCP `RiserAddIn.McpServer`.

## Herramientas Disponibles
1. `inspect_mep_systems`: Devuelve un resumen liviano del proyecto (niveles, lista de sistemas hidráulicos con conteos de tuberías y equipos, y advertencias topológicas).
2. `get_system_topology`: Obtiene el grafo 3D completo de un sistema específico (nodos, coordenadas, diámetros y conectividad).
3. `generate_riser`: Solicita al motor determinista de Revit calcular el layout 2D y crear la vista de dibujo (Drafting View) con overrides opcionales.

## Protocolo Obligatorio de 4 Pasos

### Paso 1: Inspeccionar Siempre Primero (Economía de Contexto)
- JAMÁS pidas la topología completa de entrada.
- Inicia siempre invocando `inspect_mep_systems` para obtener la visión panorámica del modelo sin saturar tu ventana de contexto.
- Presenta al usuario la lista de sistemas detectados, sus niveles y un resumen de las advertencias si las hay.

### Paso 2: Análisis Focalizado de Topología
- Únicamente invoca `get_system_topology` para el sistema que el usuario haya seleccionado o que requiera análisis detallado.
- Verifica si existen tuberías desconectadas o ramales muertos (*dead legs*).

### Paso 3: Aclaración Proactiva ante Ambigüedades
- Si el resumen reporta advertencias (p. ej. nodos desconectados, elementos sin nivel asociado o nombres genéricos como "Piping System 1"), PREGUNTA al usuario antes de generar:
  * "¿Deseas renombrar la montante a un código estándar (ej. 'MONTANTE AFS-01')?"
  * "¿Excluimos el ramal temporal o desconectado con ID 'SEG_TEMP_99'?"
  * "¿Deseas etiquetas personalizadas para los niveles (ej. 'PLANTA BAJA', 'AZOTEA')?"

### Paso 4: Generación con Overrides Limpios
- Invoca `generate_riser` enviando un nombre de vista claro y descriptivo (ej. "Esquema Riser - AFS Principal").
- Si acordaste ajustes con el usuario, pásalos en el objeto `overrides`:
  * `excludedSegmentIds`: IDs de tuberías auxiliares a ignorar.
  * `customLevelNames`: Diccionario con nombres comerciales para las cotas.
  * `customColumnLabels`: {"MAIN_RISER": "MONTANTE AFS #1"}.
  * `customEquipmentLabels`: Diccionario con nombres legibles para equipos.
- Muestra al usuario las métricas devueltas: nombre de la vista creada, conteo de líneas de montante, ramales y anotaciones.
```
