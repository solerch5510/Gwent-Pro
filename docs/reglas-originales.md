# Reglas del juego original (proyecto Unity)

Mapa de cómo están implementadas las reglas en los scripts de Unity (`Gwent Pro/Assets/`), escrito antes de reconstruirlas en el motor headless. Las reglas corregidas que usa el motor están en [reglas-canonicas.md](reglas-canonicas.md).

## 1. Cartas y datos

Las cartas son ScriptableObjects `Card2` (`Scripts/AT.._/Card2.cs`) guardados en
`Prefabs/Deck Cards Prefabs/**.asset`. Campos que importan para las reglas:

| Campo | Significado |
|---|---|
| `power` / `basedPower` | poder actual (los efectos lo mutan) y poder base |
| `classCard` | `SilverCard`, `GoldenCard`, `Clima`, `Buff`, `Decoy Card`, `MasterCard` (líder) |
| `Zone` | `Melee`, `Range`, `Siege`, `C(M)`/`C(R)`/`C(S)` (clima), `Buff` |
| `whichEffectIs` | número de efecto (0–10, ver 1.5) |
| `playerID` | `true` = jugador 1 (Paladins), `false` = jugador 2 (Monsters) |

Según los `.asset` hay **42 cartas + 1 líder por facción**, con diseño simétrico:

| Rol | Paladins (J1) | Monsters (J2) |
|---|---|---|
| Oro, efecto 4 (borra fila) | Verdugo Primordiano 6 M | Comandante Magir 6 M |
| Oro, efecto 2 (borra la más fuerte) | Raxul el asesino 1 M | Jiko el débil 1 M |
| Oro, efecto 3 (roba 1) | The Eldest Daora 7 S | Golem II 7 S |
| Plata ×3, efecto 1 (borra la más débil) | Arquero Primordiano 4 R | Esqueleto Lancelot 3 M |
| Plata ×3, efecto 5 (promedio) | Jinete Primordiano 3 R | Caballero Abandonado 3 M |
| Plata ×3, efecto 6/7 (carta repetida) | Pandemonium Knight 2 M | Esqueletos Arqueros 2 R |
| Plata sin efecto | 8 tríos (3–6 de poder) | 8 tríos (2–6 de poder) |
| Clima | Escarcha Densa, Niebla Abrumadora, Cielo Roto | ídem |
| Despeje | Sale el Sol | ídem |
| Buff (×2 a una fila) | For Honor | For Honor |
| Señuelo | Hereje | Decoy |
| Líder (pasivo) | Ethernythus: gana los empates | Lord del Caos: una carta aleatoria sigue en el campo |

> A verificar en Unity: `DrawCard` tiene 54 ranuras (`Card1..Card54`) cableadas en la escena; no he podido comprobar
> qué prefab hay en cada una (algunas pueden estar vacías o repetidas). Las cifras de arriba salen de los `.asset`.

## 2. Estado del tablero

No existe un objeto "estado": el estado **es la jerarquía de la escena**.

| Concepto | Dónde vive en el código |
|---|---|
| Mano | `Players.Player1.Cards` / `Player2.Cards` (`List<GameObject>`) |
| Mazo | `DrawCard.Cards` / `DrawCard2.Cards` (`List<GameObject>` de prefabs) |
| Filas M/R/S de cada jugador | hijos (`Transform`) de 6 GameObjects (`player1M`… `player2S`) |
| Cementerios | hijos de `Graveyard1` / `Graveyard2` |
| Ranuras de clima y buff | GameObjects con `Zones` + `ClimaDespeje` / `BuffFila` |
| Turno, pases, puntos, rondas | `static` en `GameManager`: `whichPlayerIs`, `endTurn1/2`, `pointsPlayer1/2`, `roundsWonByPlayer1/2` |
| Listas de "ya afectada" | `static List<CardDisplay>` en `BuffFila`, `SameCardEffect`, `ClimaDespeje` |

## 3. Partida, turnos y rondas

1. **Robo inicial**: 10 cartas desde el principio de la lista del mazo (índice 0, **sin barajar**: el orden es fijo).
2. **Mulligan**: cada jugador hace clic en exactamente 2 cartas; se destruyen y roba 2 al azar (`CardReplacement`).
3. **Turno**: el jugador arrastra **una** carta a una zona válida (`DragDrop.WichZoneIs`: la `Zone` de la carta
   tiene que coincidir con la de la zona y el jugador también). Se aplica su efecto y `GameManager.passTurn` le da el turno al rival.
   Si el rival ya pasó, el jugador sigue jugando.
4. **Pasar**: botón `PassScript` → `GameManager.round()`, que marca `endTurn` del jugador actual.
   Quedarse sin cartas en la mano equivale a pasar.
5. **Fin de ronda** (los dos pasaron):
   - gana quien tenga más puntos; **el empate lo gana J1** (es el pasivo de Ethernythus, escrito directamente en `whoWinsTheRound`);
   - el ganador empieza la ronda siguiente;
   - se restaura el poder base de todas las cartas, y las cartas de las filas, los climas y los buffs van al cementerio;
   - **J2 conserva en el campo una carta aleatoria** (pasivo de Lord del Caos, en `Points_Counter2.moveToCementerio`);
   - cada jugador roba 2 al azar sin pasar de 10 en la mano (`drawnTwoCards`).
   - Ojo: `endTurn1/2` vuelven a `false` solo al pulsar el botón del cartel (`CongratulationsButton`), es decir, depende de la UI.
6. **Victoria**: el primero en ganar 2 rondas. Como los empates van a J1, nunca hay empate de partida y como mucho se juegan 3 rondas.

## 4. Puntuación

`Points_Counter` / `Points_Counter2` recalculan **en cada frame** (`Update`) la suma de `card.power` de las 3 filas
y la escriben en `GameManager.pointsPlayerX`.

## 5. Efectos (`Effects.ApplyEffect`, se aplican al soltar la carta)

Los efectos solo eligen como objetivo cartas que **no son de oro** de las 6 filas.

| # | Implementación real | Observación |
|---|---|---|
| 0 | nada | |
| 1 | manda al cementerio la carta de menor poder de la lista "débil" | ⚠️ la lista "débil" **solo contiene cartas de J1**: si la juega J2 funciona ("campo rival"), pero si la juega J1 **elimina una carta propia** |
| 2 | manda al cementerio la carta de mayor poder de todo el campo | puede ser propia |
| 3 | roba 1 carta (desde el principio del mazo, tope 10) | |
| 4 | de las filas no vacías, la que tiene menos cartas va entera al cementerio (salvo las de oro) | el bucle `for i<4` repite 4 veces lo mismo, sin efecto |
| 5 | todas las cartas no de oro del campo pasan a valer `(puntosJ1+puntosJ2+3)/nCartas` (0 → 3) | usa los puntos del frame anterior |
| 6 / 7 | poder = base × (n.º de cartas con ese efecto en la fila), J1 usa 6 y J2 usa 7 | va en `SameCardEffect.Update`, no en `ApplyEffect` |
| 9 | ejecuta el `OnActivation` de una carta creada con el DSL | |
| 10 | −5 a la carta más fuerte | ninguna carta lo usa |

**Efectos continuos (en `Update` y `OnTransformChildrenChanged`):**

- **Clima** (`ClimaDespeje`, una ranura por tipo de fila): mientras haya un clima en la ranura, las cartas de **plata**
  de esa fila **en los dos lados** pasan a valer 1. Si la fila tiene buff, la carta sale de la lista del buff y,
  en el siguiente frame, `BuffFila.Update` la vuelve a duplicar: con clima y buff la carta vale 1 × 2 = 2.
  Lo mismo ocurre con las cartas repetidas (`SameCardEffect` multiplica ese 1 por el número de copias).
- **Despeje** ("Sale el Sol", solo cabe en la ranura `C(R)`): devuelve el poder base a **todas** las filas
  (de paso deshace también el buff y los efectos 5 y 10, y borra las listas estáticas), y manda los climas y el propio despeje al cementerio.
- **Buff** ("For Honor", ranura `Buff` de una fila): multiplica ×2 las cartas de plata de la fila, incluidas las que lleguen después.
- **Señuelo**: se suelta encima de una carta **de plata propia que esté en el campo**; esa carta vuelve a la mano con su poder base
  y el señuelo ocupa su sitio. Cuenta como jugada.

## 6. DSL (`Ajustes 2do Proyecto/`)

- `Lexer` → `Token`s → `Parser` (descenso recursivo, unas 3000 líneas, con chequeo semántico de tipos por scope) → AST
  (`effect { Name, Params, Action: (targets, context) => {...} }` y
  `card { Type, Name, Faction, Power, Range, OnActivation: [ { Effect, Selector{Source, Single, Predicate}, PostAction } ] }`).
- El `Interpreter` recorre el AST. Expone `context.Hand/Deck/Field/Graveyard(player)`, `TriggerPlayer`, `Board` y, sobre listas,
  `Find`, `Push`, `SendBottom`, `Pop`, `Remove`, `Shuffle` y `Add`, más las propiedades de carta `Power`, `Name`, `Type`, `Faction`, `Owner`.
- `CardVisit` crea un `Card2` con `whichEffectIs = 9`, lo guarda con `AssetDatabase` (**solo funciona en el Editor**) y sustituye una carta del mazo.

## 7. Lógica pura frente a lo acoplado a Unity

| Archivo | Grado de acoplamiento |
|---|---|
| `Lexer.cs`, `Tokens.cs`, `AST.cs`, `Literales`, `Operadores`, `Scopes`, `Parametros*`, `Variables`, `Argument`, `Grupo de Instrucciones` | **casi puros**: solo `using UnityEngine` y `Debug.Log` → se portan casi tal cual |
| `Parser.cs` | puro, salvo unos 50 `Debug.Log` |
| `Structs.cs` (`CardStruct`/`FieldStruct`/`ContextStruct`) | **acoplado**: envuelve `GameObject`, `GetComponent<CardDisplay>`, `GameObject.Find("GameManager")` |
| `Interpreter.cs` | **acoplado**: `Instantiate`, `Destroy`, `AssetDatabase`, `GameManager` estático |
| `GameManager`, `Effects`, `ClimaDespeje`, `BuffFila`, `SameCardEffect`, `Points_Counter*`, `DrawCard*`, `CardReplacement`, `DragDrop` | **reglas mezcladas con UI**: estado en `Transform`, `SetActive`, `FindObjectOfType`, `Update` por frame |
| `CardDisplay`, `CardZoom`, `SceneController`, `CongratulationButton`, `MenuInicial`, `EditionButton`, `CardBack1`, `InteractableObject` | UI pura |

**Conclusión**: las reglas hay que **reescribirlas** (no se pueden extraer tal cual), pero el **front-end del DSL sí se puede rescatar**
(Lexer, Parser, AST y Scopes). Lo que hay que reescribir del DSL es `Structs` y el `Interpreter`, para que trabajen contra el `GameState` nuevo.

## 8. Bugs e inconsistencias encontrados (para decidir si se corrigen)

1. Efecto 1 jugado por J1 elimina una carta propia.
2. El efecto 4 repite el mismo bucle 4 veces sin necesidad.
3. El efecto 5 usa los puntos del frame anterior; además el clima y el buff se recalculan en `Update` y pueden pisar ese valor según el orden de ejecución.
4. El robo inicial sale siempre en el mismo orden (no hay barajado); el resto de robos son aleatorios.
5. El despeje restaura el poder base de todo, así que borra también buffs y efectos permanentes.
6. El reinicio de ronda depende de un botón de la UI (`endTurn` solo se pone a `false` ahí).
7. Si el mazo se vacía, `drawnTwoCards` hace `LogError` y después falla con un índice fuera de rango.
8. `CardStruct.Acces("Power")` devuelve `basedPower` y no el poder actual.

---

