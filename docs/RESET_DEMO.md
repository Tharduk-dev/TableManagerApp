# TableManager — Preparar la base de datos para la demostración

## Objetivo

Dejar vacía la tabla `nobel` de MariaDB en Railway antes de presentar la aplicación, para demostrar la importación del CSV desde cero. Se conservan los usuarios, las tablas y el historial de migraciones de Entity Framework.

> **ATENCIÓN:** este procedimiento elimina definitivamente todos los registros Nobel y reinicia su contador de identificadores. Utilizar únicamente en el entorno de demostración. Si necesitas conservar los datos, realiza antes una copia de seguridad.

## 1. Preparar TableManager

Desde la aplicación de consola, conectada a Railway:

1. Iniciar sesión.
2. Guardar los cambios pendientes, si se quieren conservar antes de realizar una copia de seguridad.
3. Cambiar al modo de persistencia `Connected` y comprobar que el cambio ha finalizado correctamente.
4. Cerrar los demás clientes y evitar operaciones concurrentes durante el vaciado.

Es importante salir del modo `Disconnected` antes de vaciar la tabla: el DataSet mantiene sus propios datos en memoria y podría conservar registros antiguos o volver a escribirlos en MariaDB.

## 2. Acceder al contenedor de MariaDB

1. Entrar en [Railway](https://railway.com/).
2. Abrir el proyecto `TableManager`, entorno `production`.
3. Seleccionar el servicio `mariadb` (no el servicio de la API).
4. Obtener el comando SSH del servicio (`Copy SSH Command`) y ejecutarlo en la terminal de macOS. Si se solicita, instalar la CLI de Railway e iniciar sesión con `railway login`.
5. Una vez dentro del contenedor, abrir el cliente de MariaDB:

```bash
mariadb -u root -p tablemanager
```

Introducir la contraseña correspondiente a `MARIADB_ROOT_PASSWORD`, disponible en las variables del servicio `mariadb` si no está sellada. No escribir la contraseña en el comando ni guardarla en este fichero.

## 3. Vaciar exclusivamente la tabla Nobel

Comprobar que estamos en la base de datos correcta y consultar el número de registros existentes:

```sql
SELECT DATABASE();
SELECT COUNT(*) FROM nobel;
```

La base de datos debe ser `tablemanager`.

Cuando se haya confirmado que los datos se pueden eliminar, ejecutar:

```sql
TRUNCATE TABLE nobel;
```

Comprobar el resultado:

```sql
SELECT COUNT(*) FROM nobel;
```

El resultado debe ser `0`.

Opcionalmente, comprobar que se conservan los usuarios y las migraciones:

```sql
SELECT COUNT(*) FROM `user`;
SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;
```

Salir del cliente MariaDB y del contenedor:

```sql
exit;
```

```bash
exit
```

## 4. Preparar la demostración

1. Abrir TableManager e iniciar sesión con un usuario existente de Railway.
2. Consultar los registros Nobel y comprobar que la lista está vacía.
3. Si se quiere demostrar el modo desconectado, cambiar a `Disconnected` para cargar el DataSet vacío.
4. Importar el CSV de los Nobel durante la presentación.
5. Guardar los cambios o cambiar a `Connected` para volcarlos a MariaDB.
6. Comprobar que los registros se han guardado correctamente.

URL de la API de producción:

```text
https://tablemanagerapp-production.up.railway.app/
```

## Resultado esperado

| Elemento | Resultado |
| --- | --- |
| Registros de `nobel` | Eliminados |
| AUTO_INCREMENT de `nobel` | Reiniciado |
| Estructura de la base de datos | Conservada |
| Usuarios de TableManager | Conservados |
| Historial de migraciones | Conservado |
| API y configuración JWT | Sin cambios |

## Recordatorios

- `TRUNCATE TABLE` no se puede deshacer mediante rollback.
- No ejecutar `DROP DATABASE`, `DROP TABLE` ni eliminar el volumen de MariaDB.
- No es necesario reconstruir Docker, reiniciar Railway ni realizar un push a GitHub.
- El despliegue de una nueva versión de la API no vacía MariaDB: los datos están en un volumen persistente.
- No guardar credenciales en el repositorio.

## Referencias

- [Railway CLI — SSH](https://docs.railway.com/reference/cli-api#ssh)
- [MariaDB — TRUNCATE TABLE](https://mariadb.com/kb/en/truncate-table/)
