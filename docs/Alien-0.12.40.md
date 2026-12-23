# Alien 0.12.40-dev

La tasa biológica incorpora RecoveryFrequency junto con VitalFactor. La cadencia de red continúa agrupada en pulsos de aproximadamente 100 ms. La cantidad curada por intervalo depende del tiempo transcurrido, los HP faltantes, la prioridad de la reserva y las confirmaciones del cliente. El comando /alien vida muestra la tasa calculada, incluida metamorfosis, y la frecuencia. Los bonos naturales del juego se computan aparte.

Se conserva la parte fraccionaria. Con un envío pendiente se acumula hasta un segundo adicional de regeneración nueva sin repetir lo ya solicitado. Si la sincronización se bloquea o hay una muerte, se descarta el saldo pendiente de envío. Las cantidades superiores al rango entero se limitan por pulso sin acumular desbordamiento.

La prueba --regen40 simula nivel 10, 120 puntos, genética superior, sin genes ni mejoras pasivas. Compara la tasa con el tiempo para recuperar 225 HP, incluida una confirmación demorada 380 ms. Usa un cliente de protocolo en TShock 6.2.1. No se ha medido la tasa gráfica en Android.
