# Navegación del Nigromante

Las almas comparten posición de combate y ruta por jugador. Cada 250 ms se evalúan NPC válidos según la distancia a la formación, al esbirro nativo de referencia y al dueño. Se prioriza la marca del jugador y se favorece conservar el objetivo. Las invocaciones móviles a distancia tienen 400 píxeles extra de búsqueda. El avispón puede detectar a 1000 píxeles desde el jugador en terreno abierto, buscar desde su invocación y perseguir hasta 1160 píxeles del dueño. El disparo conserva su alcance de 550 píxeles y la formación busca una separación de 300.

Si falta visión directa se explora una cuadrícula de 16 píxeles, con hasta 720 expansiones por búsqueda y una búsqueda por pulso por ejército. Se recortan trayectos visibles y se revalida el siguiente tramo al moverse. Las rutas fallidas se vuelven a intentar después de 1,25 segundos. El límite de búsqueda puede impedir resolver laberintos largos. Los centinelas conservan su anclaje y las familias que atraviesan bloques conservan esa propiedad.

Las pruebas se ejecutan en TShock 6.2.1 con un cliente de protocolo y las invocaciones nativas inmovilizadas. Para repetirlas usa .NET 9, TSHOCK_DIR, dotnet build tests/Unit -c Release, dotnet tests/Unit/bin/Release/net9.0/Origins.Tests.dll y python3 tests/Integration/smoke.py --necro-combat.
