# WPF.7, WPF.8 y WPF.9 — cierre de vistas

Base revisada: `d25137f8d90eed225084906bb11c3e500312887f` (`master`).

## Incorporación

1. Copiar el contenido de `TableManager.WPF/Views` a la carpeta `Views` del proyecto WPF, conservando las rutas. Son seis archivos nuevos (tres UserControl y sus code-behind) y dos archivos existentes que se sustituyen (`Views/MainWindow.xaml` y `Views/MainWindow.xaml.cs`). No sustituir el MainWindow que está en la raíz del proyecto.
2. Sustituir `TableManager.WPF/App.xaml.cs`. Si existen cambios locales posteriores a la base, revisar el diff antes de sustituir los tres archivos existentes.
3. Opcionalmente copiar `WPF_DEUDA_TECNICA.md` a la raíz del repositorio. Este archivo solo documenta las mejoras aplazadas.
4. No modificar `App.xaml`, los estilos, el `.csproj`, los DAO, la API ni los contratos. El SDK de WPF incluye automáticamente los nuevos XAML como `Page`.

## Qué hace cada vista

- `ConfigurationView`: lee el modo activo y los cambios pendientes; permite cambiar de modo con contraseña, deshacer la última operación, guardar en MariaDB, elegir un CSV, validarlo y realizar una importación incremental o sustitutiva. Importa utilizando el DAO activo del servidor. Para importar a otro mecanismo de acceso, cambiar primero el modo. Los bytes validados son los mismos que se envían a importar. Los botones se bloquean durante las peticiones y se vuelve a consultar el estado después de operaciones de escritura.
- `UsersView`: consulta el listado, crea cuentas, activa/desactiva cuentas y cambia la contraseña propia. Valida 3–100 caracteres para el nombre, 12 caracteres de contraseña y coincidencia de las dos contraseñas nuevas. La contraseña actual se introduce en el primer bloque para cada operación y se limpia al enviarla. El ID de la propia cuenta se obtiene del JWT en la API; el cliente no lo envía al cambiar contraseña.
- `AssistantView`: chat con historial de mensajes y una tabla de columnas automáticas por respuesta. Recibe opcionalmente una función `Func<string, Task<DataTable>>`. Sin esa función, el envío permanece deshabilitado y se muestra el aviso de integración pendiente. No hay respuestas simuladas ni llamadas directas al MCP desde WPF.

## Conexión del asistente

Cuando se conozca el contrato de la API, implementar el servicio HTTP correspondiente en `TableManager.ApiClient` reutilizando el HttpClient autenticado. Adaptar su respuesta a un `DataTable` y pasar su método a `AssistantView`, por ejemplo `new AssistantView(assistantService.QueryAsync)` si su firma es `Task<DataTable> QueryAsync(string prompt)`. No es una referencia a un servicio existente: solo ilustra cómo conectarlo. El cliente MCP sigue en el backend.

## Publicación y comprobaciones

```bash
dotnet publish TableManager.WPF/TableManager.WPF.csproj -c Release -r win-x64 --self-contained true
```

Probar con la API actualizada al commit de base o posterior compatible. No se requiere un nuevo despliegue de la API para estas vistas.

- Configuración: comprobar modo en cabecera, contraseña incorrecta, cambio de modo, CSV válido e inválido, importación incremental/sustitutiva, cambios pendientes, deshacer y guardar. Usar un dataset de prueba si se van a sustituir datos.
- Usuarios: comprobar listado, creación, contraseña corta y confirmación distinta, duplicados, activación/desactivación, imposibilidad de desactivar la cuenta propia, cambio de contraseña y nuevo inicio de sesión.
- Asistente IA: abrir el chat, comprobar entrada de texto y aviso de conexión pendiente. La tabla real se prueba al integrar el servicio.
- Comprobar login, Master/Detail y navegación existentes. Guardar cambios pendientes antes de desplegar de nuevo el backend.

## Límites

Se ha comprobado la coherencia estática de los archivos XAML, recursos y nombres de eventos con el proyecto. El entorno de generación no dispone del SDK .NET ni del runtime gráfico de WPF, por lo que la compilación, publicación y pruebas en CrossOver quedan pendientes. No se ha modificado el repositorio. El modo de acceso es global del servidor y no se mantiene una caché local de los registros; no se han añadido servicios de navegación ni nuevas dependencias.
