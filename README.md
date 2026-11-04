# RiserAddIn - Generador de Risers para Autodesk Revit

[![Revit API](https://img.shields.io/badge/Revit%20API-2023%20--%202027-blue.svg)](https://www.autodesk.com/products/revit/overview)
[![Framework](https://img.shields.io/badge/.NET-4.8%20%7C%20Core-blueviolet.svg)](https://dotnet.microsoft.com/)
[![SDK](https://img.shields.io/badge/Template-Nice3Point-orange.svg)](https://github.com/Nice3point/RevitTemplates)
[![Architecture](https://img.shields.io/badge/Architecture-Clean%20Architecture%20%2B%20MVVM-success.svg)](#arquitectura-del-software)

**RiserAddIn** es un complemento (*add-in*) para **Autodesk Revit** enfocado en la automatización del diseño, modelado y generación de columnas montantes verticales (**Risers**) e isométricos para instalaciones MEP (mecánicas, eléctricas, hidrosanitarias y gas).

Desarrollado en **C#** utilizando el ecosistema y SDK de **[Nice3Point](https://github.com/Nice3point)**, el proyecto sigue los principios de **Clean Architecture** (Arquitectura Limpia) y el patrón **MVVM** (Model-View-ViewModel) en WPF, garantizando alta modularidad, testabilidad y soporte para múltiples versiones de Revit.

---

## 🎯 Propósito del Proyecto

El modelado y verificación de montantes verticales a través de múltiples niveles en Revit es una tarea altamente repetitiva, propensa a errores humanos y consumidora de tiempo para modeladores y coordinadores BIM.

**RiserAddIn** tiene como objetivos principales:

1. **Automatizar el modelado de montantes**: Crear y conectar columnas verticales de tuberías, ductos y conduits a través de múltiples niveles de forma consistente.
2. **Estandarización y alineación**: Mantener alineaciones precisas en shafts/patinillos técnicos y acoplar accesorios de transición y derivaciones automáticamente.
3. **Propagación de parámetros y datos**: Transferir información de sistemas, diámetros, flujos y numeración a lo largo de todo el recorrido del riser.
4. **Optimización del flujo de trabajo BIM/MEP**: Reducir significativamente las horas invertidas en tareas manuales y garantizar la consistencia del modelo.

---

## 🏛️ Arquitectura del Software

El proyecto implementa **Clean Architecture** para desacoplar las reglas de negocio de la API propietaria de Revit, junto con **MVVM** para una interfaz de usuario desacoplada y reactiva en WPF.

```mermaid
graph TD
    subgraph Presentation ["Capa de Presentación (UI & Revit Entry)"]
        Ribbon["Revit Ribbon / ExternalApplication"]
        Commands["ExternalCommands (StartupCommand)"]
        Views["WPF Views (XAML)"]
        ViewModels["ViewModels (MVVM)"]
    end

    subgraph Application ["Capa de Aplicación (Casos de Uso)"]
        UseCases["Casos de Uso (Generación de Risers)"]
        AppServices["Servicios de Aplicación & Orquestadores"]
        DTOs["DTOs & Mapeadores"]
    end

    subgraph Domain ["Capa de Dominio (Núcleo)"]
        Entities["Modelos de Dominio (Riser, Segmentos, Niveles)"]
        DomainServices["Lógica de Cálculo y Reglas MEP"]
        Interfaces["Interfaces de Repositorios y Servicios"]
    end

    subgraph Infrastructure ["Capa de Infraestructura (Revit & Datos)"]
        RevitAdapters["Revit API Adapters (Nice3Point Toolkit)"]
        TransactionHandler["Gestión de Transacciones"]
        GeometryUtils["Cálculos Geométricos en Revit"]
    end

    Commands --> ViewModels
    Views <--> ViewModels
    ViewModels --> UseCases
    UseCases --> DomainServices
    UseCases --> Interfaces
    DomainServices --> Entities
    Infrastructure -.->|Implementa| Interfaces
    UseCases --> Infrastructure
```

### Capas del Sistema

- **Domain (Dominio)**: Contiene los modelos base (definición de Riser, niveles, segmentos, diámetros, tipos de sistema), reglas de cálculo y validaciones independientes de la API de Revit.
- **Application (Aplicación)**: Orquesta la ejecución de los casos de uso (ej. `GenerateRiserUseCase`, `CalculateFittingsUseCase`), coordinando las entradas del usuario con la lógica de negocio.
- **Infrastructure (Infraestructura / Revit API)**: Contiene los adaptadores que interactúan directamente con `Autodesk.Revit.DB` y `Nice3point.Revit.Toolkit` (transacciones, colectores de elementos, creación de familias/tuberías y parámetros).
- **Presentation (Presentación - MVVM & Ribbon)**:
  - **Views**: Interfaces de usuario responsivas y modernas en WPF.
  - **ViewModels**: Exponen comandos y estado reactivo para las vistas, consumiendo los casos de uso.
  - **Commands**: Puntos de entrada de Revit (`ExternalCommand`) gestionados por el Ribbon.

---

## 🛠️ Stack Tecnológico

| Componente | Tecnología / Librería |
| :--- | :--- |
| **Lenguaje** | C# 12+ |
| **Frameworks** | .NET Framework 4.8 / .NET Core (según versión de Revit) |
| **Plataforma BIM** | Autodesk Revit 2023, 2024, 2025, 2026, 2027 |
| **SDK & Plantilla** | [Nice3point.Revit.Sdk](https://github.com/Nice3point/RevitTemplates) (v6.3.2) |
| **Herramientas Revit** | `Nice3point.Revit.Toolkit`, `Nice3point.Revit.Extensions` |
| **UI Framework** | Windows Presentation Foundation (WPF) con patrón MVVM |

---

## 📁 Estructura del Repositorio

```text
RiserAddIn/
├── RiserAddIn.sln                  # Solución principal
├── RiserAddIn/
│   ├── RiserAddIn.csproj           # Configuración multi-versión Nice3point SDK
│   ├── RiserAddIn.addin            # Manifiesto de registro para Revit
│   ├── Application.cs              # Entrada de la aplicación (IExternalApplication, Ribbon)
│   ├── Commands/                   # Comandos de Revit (ExternalCommand)
│   │   └── StartupCommand.cs       # Comando de inicio
│   ├── Resources/                  # Recursos estáticos (Iconos del Ribbon, estilos)
│   │   └── Icons/
│   ├── Core/                       # Capas de Dominio y Aplicación (Clean Architecture)
│   │   ├── Domain/                 # Entidades, Enums, Reglas y Contratos
│   │   └── Application/            # Casos de uso y DTOs
│   ├── Infrastructure/             # Adaptadores de Revit API, Geometría y Transacciones
│   └── Presentation/               # Vistas WPF y ViewModels (MVVM)
│       ├── Views/
│       └── ViewsModel/
└── skills/                         # Guías y convenciones Nice3point / Revit API
```

---

## 🚀 Compilación y Entorno de Desarrollo

### Requisitos Previos

- [.NET SDK](https://dotnet.microsoft.com/download) compatible (soporte para .NET Framework 4.8 y .NET 8).
- Al menos una versión instalada de **Autodesk Revit** (2023 a 2027).
- IDE recomendado: **JetBrains Rider** o **Visual Studio 2022**.

### Configuraciones de Compilación

El proyecto soporta compilación y depuración condicional por versión de Revit mediante las configuraciones del SDK de Nice3Point:

- `Debug.R23` / `Release.R23` → Revit 2023
- `Debug.R24` / `Release.R24` → Revit 2024
- `Debug.R25` / `Release.R25` → Revit 2025
- `Debug.R26` / `Release.R26` → Revit 2026
- `Debug.R27` / `Release.R27` → Revit 2027

Al compilar en modo `Debug`, el SDK desplegará automáticamente el archivo `.addin` y los ensamblados en el directorio de complementos de Revit de tu usuario:
`%AppData%\Autodesk\Revit\Addins\<Versión>\`

---

## 📄 Licencia

Este proyecto está bajo la licencia que determine el equipo de desarrollo. Consulta el archivo `LICENSE` para más detalles.
