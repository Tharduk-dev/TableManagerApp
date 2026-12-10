# TableManager · Nobel Collection

**Proyecto final RA1 — Programación de Inteligencia Artificial**

Aplicación para la gestión y consulta de los premios Nobel a partir de un dataset de Kaggle (1901–2016). Integra una API REST, autenticación JWT, dos sistemas de persistencia intercambiables, clientes de consola y WPF y un asistente de inteligencia artificial basado en MCP.

![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![C%23](https://img.shields.io/badge/C%23-ASP.NET%20Core-239120)
![MariaDB](https://img.shields.io/badge/MariaDB-Code%20First-003545)
![MCP](https://img.shields.io/badge/MCP-STDIO-555555)
![Docker](https://img.shields.io/badge/Docker-2496ED)

## Funcionalidades

- Inicio de sesión mediante JWT y gestión de usuarios con contraseñas almacenadas como hash.
- Operaciones CRUD sobre los registros Nobel, búsqueda, filtros LINQ y paginación.
- Importación y validación de CSV desde ambas interfaces, en modo incremental o sustitutivo.
- Persistencia conectada mediante Entity Framework Core y MariaDB, o desconectada mediante `DataSet` en memoria.
- Cambio del modo de persistencia en ejecución, guardado de cambios pendientes y deshacer operaciones en memoria.
- Consultas mediante MCP: reglas manuales y lenguaje natural con un LLM, con selección de enrutador desde ambos clientes.
- Configuración centralizada, patrón Options, inyección de dependencias y programación asíncrona.
- Despliegue del backend con Docker y Railway, conectado a un servidor privado Ollama mediante WireGuard.

## Arquitectura

```mermaid
flowchart TD
    C[Consola - Spectre.Console] --> HC[ApiClient]
    W[WPF] --> HC
    HC -->|REST + JWT| API[ASP.NET Core API]
    API --> DAO{INobelDao}
    DAO --> EF[NobelDao - EF Core]
    DAO --> DS[NobelDisconnectedDao - DataSet]
    EF --> DB[(MariaDB)]
    DS -->|Carga y guardado| DB
    API --> MCP[MCPClientService]
    MCP <-->|STDIO| MS[MCPServer]
    MS -->|REST local + JWT| API
    MCP <-->|API compatible con OpenAI| LLM[Ollama]
```

La API concentra la lógica de acceso a los datos. Los clientes reutilizan los servicios de `ApiClient` y los contratos compartidos, sin acceder directamente a MariaDB. El servidor MCP consulta la propia API, por lo que utiliza el mismo modo de persistencia y el mismo conjunto de datos que las interfaces.

### Proyectos de la solución

| Proyecto | Responsabilidad |
| --- | --- |
| `TableManager.Api` | API REST, JWT, importación CSV y cliente MCP. |
| `TableManager.ApiClient` | Servicios HTTP compartidos por los clientes y MCPServer. |
| `TableManager.Contracts` | DTO de petición y respuesta, enumeraciones y rutas REST. |
| `TableManager.Modelo` | Modelo de datos Nobel y usuarios. |
| `TableManager.Repositorio` | Interfaces DAO, EF Core, DataSet y migraciones. |
| `TableManager.Consola` | Interfaz de terminal con Spectre.Console. |
| `TableManager.WPF` | Interfaz de escritorio XAML con navegación Master/Detail. |
| `TableManager.MCPServer` | Herramientas MCP para consultar los premios Nobel. |

## Asistente de inteligencia artificial

El asistente utiliza dos mecanismos de enrutamiento, seleccionables en la configuración de consola y WPF:

| Modo | Comportamiento |
| --- | --- |
| `Hybrid` | Ejecuta primero las reglas manuales. Las consultas restantes pasan al LLM. |
| `LlmOnly` | Envía todas las consultas al LLM. |

Ejemplos de consultas:

- `año 2011`
- `laureado Marie Curie`
- `¿Qué premios Nobel recibió Marie Curie?`

Las reglas devuelven registros estructurados que cada cliente representa como una tabla. El LLM puede descubrir e invocar las herramientas `search_nobel_laureates` y `get_nobel_by_id`, y elaborar una respuesta en lenguaje natural a partir de sus resultados.

## Puesta en marcha local

### Requisitos

- SDK de .NET 10 y Git.
- Docker y Docker Compose.
- Windows para ejecutar WPF (también se ha utilizado CrossOver en macOS).
- Ollama y un modelo compatible con llamadas a herramientas para las consultas mediante LLM. Las reglas manuales no requieren Ollama.

### 1. Clonar el repositorio y configurar MariaDB

```bash
git clone https://github.com/Tharduk-dev/TableManagerApp.git
cd TableManagerApp
cp .env.example .env
```

Completar `.env` con contraseñas propias, `JWT_KEY` (al menos 32 bytes), `BOOTSTRAP_USERNAME` y `BOOTSTRAP_PASSWORD` (mínimo 12 caracteres). No subir este archivo a GitHub.

```bash
docker compose up -d mariadb
```

### 2. Configurar y ejecutar la API

Desde la raíz del repositorio, configurar los secretos de desarrollo (sustituir los valores de ejemplo por los de `.env`):

```bash
dotnet user-secrets set "ConnectionStrings:MariaDB" "Server=127.0.0.1;Port=3307;Database=tablemanager;User ID=tablemanager;Password=TU_PASSWORD;" --project TableManager.Api
dotnet user-secrets set "Jwt:Key" "TU_CLAVE_JWT_DE_AL_MENOS_32_BYTES" --project TableManager.Api
dotnet user-secrets set "BootstrapUser:UserName" "TU_USUARIO" --project TableManager.Api
dotnet user-secrets set "BootstrapUser:Password" "TU_PASSWORD_DE_12_O_MAS_CARACTERES" --project TableManager.Api
dotnet user-secrets set "McpServer:ApiBaseUrl" "http://localhost:5063/" --project TableManager.Api
dotnet run --project TableManager.Api --launch-profile http
```

La API aplica automáticamente las migraciones de EF Core y crea el usuario inicial si la tabla de usuarios está vacía. Swagger está disponible en desarrollo en <http://localhost:5063/swagger/index.html>.

Para el LLM local, arrancar Ollama y disponer del modelo configurado en `AI:Model` (`qwen3.5:9b` por defecto), o configurar otro modelo y endpoint compatibles en los secretos de desarrollo.

### 3. Ejecutar los clientes

Configurar `Api:BaseUrl` en el `appsettings.json` de cada cliente con `http://localhost:5063/` (o utilizar un `appsettings.Development.json` local con el entorno Development activo).

**Consola:**

```bash
dotnet run --project TableManager.Consola
```

**WPF:**

```bash
dotnet publish TableManager.WPF/TableManager.WPF.csproj -c Release -r win-x64 --self-contained true
```

Ejecutar `TableManager.WPF.exe` desde `TableManager.WPF/bin/Release/net10.0-windows/win-x64/publish/`. Comprobar la URL de la API en el `appsettings.json` publicado.

Iniciar sesión e importar el CSV original de Kaggle desde la opción de importación de la consola o desde Configuración en WPF. El fichero de premios Nobel se obtiene por separado; `personas.csv` es un ejemplo anterior, no el dataset del proyecto.

## Despliegue en Docker y Railway

El repositorio incluye un `Dockerfile` multietapa que publica la API y MCPServer en una misma imagen, y un `docker-compose.yml` para ejecutar la API y MariaDB en contenedores independientes. Para ejecutar ambos servicios localmente, utilizar `docker compose up -d --build` con `.env` configurado; la API quedará en el puerto `8080`. Para utilizar MCP en ese entorno, añadir `McpServer__ApiBaseUrl=http://127.0.0.1:8080/` a las variables del servicio API y configurar un endpoint de Ollama accesible desde el contenedor (no el localhost del equipo anfitrión).

En Railway, el backend se distribuye en tres servicios:

```mermaid
flowchart LR
    U[Consola / WPF] -->|HTTPS + JWT| A
    subgraph R[Railway]
        A[API + MCPServer] --> D[(MariaDB)]
        A -->|Red privada| P[WireProxy]
    end
    P <-->|VPN WireGuard| O[Ollama - servidor privado]
```

**API de producción:** <https://tablemanagerapp-production.up.railway.app/> (disponible mientras los servicios estén activos).

El servidor Ollama permanece en infraestructura propia, sin exponer públicamente su puerto. WireProxy establece el túnel WireGuard desde Railway. Las credenciales y claves se configuran mediante variables de entorno, fuera del repositorio.

Los datos de MariaDB se conservan en su volumen. Los cambios pendientes del DataSet y el historial de conversación son volátiles; se deben guardar los cambios antes de detener o redesplegar la API.

## Capturas de pantalla

### Cliente de consola

<p>
<img width="1512" height="904" alt="s001" src="https://github.com/user-attachments/assets/18a5c244-8e10-45a8-91ab-198707931873" />
</p>

<p>
<img width="1511" height="907" alt="s002" src="https://github.com/user-attachments/assets/90f5dc31-56ef-4bf6-be7d-7edf4f6b1fd2" />
</p>

<p>
<img width="1146" height="640" alt="s003" src="https://github.com/user-attachments/assets/aee71115-7b31-472d-9fac-0640f751203b" />
</p>

<p>
<img width="847" height="901" alt="s004" src="https://github.com/user-attachments/assets/8bfa45a1-f411-4cc5-a402-5ae1ba8ab36e" />
</p>

<p>
<img width="675" height="667" alt="s006" src="https://github.com/user-attachments/assets/4aa95807-1a75-4a60-a5d8-d8266b2006df" />
</p>

<p>
<img width="682" height="526" alt="s007" src="https://github.com/user-attachments/assets/57b76a8a-10dc-4fd1-a1b9-584f2cbc7533" />
</p>

<p>
<img width="1276" height="897" alt="s008" src="https://github.com/user-attachments/assets/511f54a8-38d8-4fc4-a67f-6e7efa98b92b" />
</p>

<p>
<img width="1446" height="647" alt="s009" src="https://github.com/user-attachments/assets/4305da96-0abd-4b50-a330-f9409e918e4a" />
</p>

<p>
<img width="1124" height="758" alt="s010" src="https://github.com/user-attachments/assets/55aabc36-f1f2-412a-8f15-d201d4e72d6d" />
</p>

<p>
<img width="493" height="205" alt="s011" src="https://github.com/user-attachments/assets/ef3dad1d-4d2a-4e41-a53b-2a8c786b1c66" />
</p>

<p>
<img width="643" height="379" alt="s012" src="https://github.com/user-attachments/assets/9a753642-0026-4b78-9634-e4b6f99ceea2" />
</p>

<p>
<img width="413" height="370" alt="s013" src="https://github.com/user-attachments/assets/491e5830-3219-46e3-8956-6bbdfbe2604b" />
</p>

<p>
<img width="568" height="451" alt="s014" src="https://github.com/user-attachments/assets/5ca702c1-b9d3-4a8b-9c2a-5be67e46f0e7" />
</p>


### Cliente WPF

<p>
<img width="898" height="519" alt="s015" src="https://github.com/user-attachments/assets/64980b76-8487-478f-b734-0d37d80aa8dd" />
</p>

<p>
<img width="1275" height="797" alt="s016" src="https://github.com/user-attachments/assets/ef562fce-41a2-42d8-90c6-b1c3f006b06e" />
</p>

<p>
<img width="1280" height="797" alt="s017" src="https://github.com/user-attachments/assets/038c86b3-60b5-4ad4-bb7b-fc8813023253" />
</p>

<p>
<img width="1278" height="799" alt="s018" src="https://github.com/user-attachments/assets/5ea31e75-4a15-4a3f-a7e0-bd0c2fb5e4e4" />
</p>

<p>
<img width="1279" height="796" alt="s019" src="https://github.com/user-attachments/assets/4aa14eac-d92b-4c7d-8bce-7d66442fd1f6" />
</p>

<p>
<img width="1275" height="797" alt="s021" src="https://github.com/user-attachments/assets/77a91725-45c4-4258-8131-a43dd13a785f" />
</p>

<p>
<img width="1273" height="797" alt="s022" src="https://github.com/user-attachments/assets/1b8d00c2-4c78-42d8-af76-1bd7d2201bd6" />
</p>

<p>
<img width="1274" height="873" alt="s023" src="https://github.com/user-attachments/assets/5514e888-f132-4842-b22b-15793c08be05" />
</p>

