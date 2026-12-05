# Registro de decisiones

Las decisiones de diseño, con su contexto. Las más recientes van al final.

---

### D1 — Reconstruir las reglas en un motor C# sin Unity
**Fecha:** 2026-12-05
**Contexto:** las reglas están mezcladas con la escena de Unity (`Transform`, `Update`, `FindObjectOfType`), así que no se pueden simular miles de partidas. Además, Unity no está instalado en el equipo de desarrollo.
**Decisión:** crear el motor `engine/` en C# puro. Corre con el .NET SDK y es una librería `netstandard2.1` con C# 9 para que Unity 2022.3 la pueda usar más adelante.
**Consecuencia:** el proyecto Unity no se toca por ahora. La conexión con Unity se hará al final.

### D2 — Reglas corregidas en lugar de copiar los bugs
**Fecha:** 2026-12-05
**Decisión:** el motor implementa las [reglas canónicas](reglas-canonicas.md), que corrigen los bugs que aparecen en [reglas-originales.md §8](reglas-originales.md).
Cada cambio está marcado en ese documento.

### D3 — El poder se calcula, no se guarda
**Contexto:** en el original cada efecto continuo (clima, buff, carta repetida) cambiaba `power` en `Update` y llevaba listas estáticas de cartas "ya afectadas". El resultado dependía del orden de ejecución.
**Decisión:** las cartas guardan solo su base y sus modificadores permanentes (`valorFijado`, `delta`). El poder se obtiene con una función pura del estado.

### D4 — El despeje solo quita los climas
**Decisión (Ernesto):** el despeje manda los climas al cementerio y no toca ni los buffs ni los modificadores de las unidades.

### D5 — Mulligan de 0 a 2 cartas
**Contexto:** el *mulligan* es el cambio de cartas al empezar la partida: después de robar la mano inicial, puedes devolver algunas cartas que no te gustan y robar otras.
En el original había que cambiar exactamente 2.
**Decisión:** se puede cambiar de 0 a 2 cartas. Así quedarse la mano tal cual también es una opción, y para los bots es una decisión de verdad. Se puede revisar más adelante.

### D6 — El DSL se migra más tarde
**Decisión (Ernesto):** primero el motor y los bots. Las cartas con efecto DSL (efecto 9) no hacen nada en el motor hasta migrar el DSL (Lexer, Parser y AST se pueden aprovechar casi tal cual).

### D7 — Empates de ronda según el líder
**Contexto:** en el original el empate siempre iba para J1, que en la práctica era el pasivo de Ethernythus (líder de Paladins) escrito directamente en el código.
**Decisión:** el desempate es una habilidad del líder. Sin ella, los dos jugadores se apuntan la ronda, y la partida puede acabar en empate.

### D8 — Aleatoriedad con semilla y estado clonable
**Decisión:** el motor usa su propio generador (`Rng`, SplitMix64) guardado en el `GameState`. Así cada partida se reproduce a partir de su semilla y `Clone()` copia también el generador, que es lo que necesita MCTS.

### D9 — Trabajo en ramas
**Decisión (Ernesto):** cada cambio va en su propia rama (por ejemplo `feature/headless-engine`) y se integra en `main` cuando está revisado.

### D10 — El clima cambia la base a 1; el buff y las repetidas se aplican encima
**Fecha:** 2026-12-05
**Contexto:** la primera versión del motor hacía que el clima *anulara* la carta (valía 1 aunque hubiera buff).
Ernesto aclaró cómo funcionaba el juego en Unity: una carta de poder 3 con buff y clima vale 1 × 2 = 2, y tras el despeje 3 × 2 = 6.
Al releer `ClimaDespeje` y `BuffFila` se confirmó: el clima saca la carta de la lista del buff y el buff la vuelve a duplicar en el siguiente frame.
**Decisión:** el clima solo sustituye la base por 1; las repetidas y el buff se aplican después, igual que en Unity.
