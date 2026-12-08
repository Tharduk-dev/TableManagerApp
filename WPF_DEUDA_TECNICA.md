# WPF — Deuda técnica (no bloquea el cierre de la base)

- Al crear un premio reutilizando un galardonado existente, revisar si se debe permitir modificar el tipo de galardonado. Actualmente se conserva el del registro representativo.
- Premios conjuntos: cuando se indique una participación compartida, gestionar también los demás galardonados que comparten ese premio. Revisar la interpretación de `PrizeShare` (numerador y denominador) y cómo identificar el conjunto de registros del mismo premio. No implementar hasta cerrar la base.

La integración real del Asistente IA con la API/MCP no es deuda opcional: sigue siendo un requisito pendiente de conectar y probar antes de la entrega.
