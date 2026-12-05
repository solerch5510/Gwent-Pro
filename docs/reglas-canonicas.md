# Reglas canónicas (las que implementa el motor)

Son las reglas del juego original ([reglas-originales.md](reglas-originales.md)) con los bugs corregidos.
Cada diferencia con el original va marcada con **(cambio)** y su motivo está en [decisiones.md](decisiones.md).

## 1. Componentes

- Dos jugadores, cada uno con una **facción** (Paladins o Monsters), un **mazo** (42 cartas) y un **líder**.
- Cada jugador tiene 3 **filas**: Cuerpo a cuerpo (Melee), Rango (Range) y Asedio (Siege).
- Hay una zona de **clima** compartida (un clima por tipo de fila, que afecta a los dos lados).

Tipos de carta:

| Tipo | Se juega en | Qué hace |
|---|---|---|
| Unidad de plata | su fila | suma su poder; le afectan el clima, el buff y los efectos |
| Unidad de oro | su fila | suma su poder base; **es inmune** a todo |
| Clima | zona de clima | las unidades de plata de esa fila (en ambos lados) valen 1 |
| Despeje | — | quita todos los climas del tablero |
| Buff | una fila propia sin buff | duplica el poder de las unidades de plata de esa fila |
| Señuelo | sobre una unidad de plata propia del tablero | esa unidad vuelve a la mano (con sus modificadores borrados) y el señuelo ocupa su sitio con poder 0 |
| Líder | no se juega | habilidad pasiva |

## 2. Preparación

1. Cada jugador baraja su mazo **(cambio: antes no se barajaba)** y roba 10 cartas.
2. **Mulligan**: primero el jugador 1 y después el 2 eligen **de 0 a 2 cartas** de la mano para cambiar **(cambio: antes eran exactamente 2)**.
   Roban el mismo número de cartas y las devueltas se barajan dentro del mazo.
3. Empieza la ronda 1 el jugador 1.

## 3. Turno

En su turno, el jugador **juega una carta** o **pasa**.

- Quien pasa no vuelve a jugar en esa ronda.
- Si el rival ya pasó, el jugador sigue jugando turnos seguidos hasta que pase.
- Si un jugador se queda sin cartas en la mano al jugar, pasa automáticamente.

## 4. Poder de una unidad

Se **calcula** cada vez a partir del estado, nunca se guarda **(cambio: antes se mutaba `power` en cada frame)**:

```
oro    → poder base
plata  → base × repetidas × (buff ? 2 : 1) + delta   (mínimo 0)
         donde base = 1 si hay clima en la fila; si no, valorFijado ?? poder base
```

- El clima **cambia la base a 1**, pero los multiplicadores se siguen aplicando encima.
  Ejemplo: una carta de poder 3 en una fila con buff vale 6; con clima vale 1 × 2 = 2; tras el despeje vuelve a 6.
- `valorFijado` lo pone el efecto *Promedio*; `delta` lo pone el efecto *−5*.
- `repetidas` solo cuenta en cartas con el efecto *Carta repetida*: es el número de copias de esa carta que hay en la misma fila.
- La **puntuación** de un jugador es la suma del poder de sus unidades.

## 5. Efectos de unidad (se aplican al jugarla)

Ningún efecto elige como objetivo unidades de oro. Si hay empate, gana la primera unidad en este orden: primero el lado del rival y después el propio; dentro de cada lado, Melee → Range → Siege; y dentro de cada fila, la que se jugó antes.

| Efecto | Qué hace |
|---|---|
| Elimina la más débil | manda al cementerio la unidad de menor poder **del rival** **(cambio: antes, si la jugaba J1, se eliminaba una propia)** |
| Elimina la más fuerte | manda al cementerio la unidad de mayor poder del tablero, sea de quien sea (salvo ella misma) |
| Roba 1 | el jugador roba 1 carta si tiene menos de 10 en la mano |
| Elimina la fila más pequeña | de las filas no vacías, la que tiene menos cartas pierde todas las cartas que no son de oro (unidades de plata y señuelos). Si hay empate, se eligen antes las filas del rival **(cambio: el desempate antes dependía del orden en la escena)** |
| Promedio | todas las unidades de plata del tablero pasan a valer `suma de sus poderes / cuántas son` (división entera), contando a la recién jugada **(cambio: antes usaba los puntos del frame anterior)** |
| Carta repetida | pasiva: ver el cálculo del poder |
| −5 a la más fuerte | la unidad de plata más fuerte del tablero (salvo ella misma) recibe −5 (ninguna carta lo usa todavía) |
| DSL | todavía no se aplica (llegará con la migración del DSL) |

Una unidad que sale del tablero pierde sus modificadores.

## 6. Fin de ronda

Cuando los dos jugadores han pasado:

1. Gana la ronda quien tenga más puntos. **Si hay empate**, la gana el jugador cuyo líder tiene *Gana los empates* (Ethernythus).
   Si ninguno de los dos lo tiene, **los dos** se apuntan la ronda **(cambio: antes el empate siempre era para J1, sin importar el líder)**.
2. Limpieza: las unidades, los señuelos, los buffs y los climas van al cementerio de su dueño. El jugador cuyo líder tiene
   *Conserva una unidad* (Lord del Caos) mantiene en el tablero una unidad propia elegida al azar, con sus modificadores borrados.
3. Si alguien llega a **2 rondas ganadas**, se acaba la partida. Si los dos llegan a la vez, es **empate**.
4. Si no, cada jugador roba 2 cartas, sin pasar de 10 en la mano.
   Empieza la ronda siguiente el ganador; si la ronda fue un empate sin desempate, empieza quien no empezó la anterior.

Como cada ronda reparte al menos un punto, la partida dura como mucho 3 rondas.

## 7. Mazo vacío

Robar con el mazo vacío no hace nada **(cambio: antes daba un error)**.
