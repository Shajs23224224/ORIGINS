# Alien 0.12.39-dev

La ampliación automática se inicia desde los 100 HP naturales con SSC, permiso origins.skill y modo active. El máximo visible respeta MaxHP y el límite seguro de 27305. Se conserva la base del personaje al reconectar. La elección normal previa se respeta.

Para usar cristales de vida o frutas cambia a /alien corazones normal, espera a que se muestre la base original y comprueba /alien vida. Tras usar los objetos y sincronizar la nueva vida natural, ejecuta /alien corazones ampliar. El cliente decide si permite consumir estos objetos según su máximo visible. Evita consumirlos en modo ampliado.

Prueba de servidor con cliente de protocolo mediante tests/Integration/smoke.py mundo.wld --early. La subida de 100 a 120 se simula mediante el informe de vida del cliente. No se prueba el consumo de objetos en Android. Los ensayos de versiones anteriores con 100 HP fijos pueden requerir modo normal.
