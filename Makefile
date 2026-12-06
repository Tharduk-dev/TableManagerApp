.PHONY: ef-migrate ef-update ef-remove

# Crear una nueva migración
# Uso: make ef-migrate name=InitialCreate
ef-migrate:
	dotnet ef migrations add $(name) --project TableManager.Repositorio --startup-project TableManager.Api

# Aplicar las migraciones pendientes
# Uso: make ef-update
ef-update:
	dotnet ef database update --project TableManager.Repositorio --startup-project TableManager.Api

# Eliminar la última migración no aplicada
# Uso: make ef-remove
ef-remove:
	dotnet ef migrations remove --project TableManager.Repositorio --startup-project TableManager.Api
	
.PHONY: help

# Mostrar los comandos disponibles
help:
	@echo "make ef-migrate name=Nombre - Crear migración"
	@echo "make ef-update              - Actualizar BBDD"
	@echo "make ef-remove              - Eliminar migración"