# Level Design Document — *Casa en el bosque*

Proyecto semestral de Animación 3D · Escena modular explorable en primera persona
Motor: **Unity 6000.6.7f1 (URP 17.6)** · Modelado: **Blender 5.2.5** · Escena: `Assets/Scenes/SC_Casa_Level01.unity`

---

## 1. Concepto

Una casa de madera aislada en un claro del bosque, al atardecer. El jugador llega por un camino de piedras iluminado por farolas, sube al porche, abre la puerta y recorre la casa: sala, cocina, baño y dormitorio. Cada habitación tiene una lámpara con su interruptor. La casa está viva: chimenea encendida, televisor, cocina con una olla, grifos y ducha, objetos que se pueden examinar y **5 notas del abuelo Tomás** repartidas por la casa. El recorrido termina en el dormitorio (meta), que solo se completa con las 5 notas.

- **Género:** exploración en primera persona, sin combate.
- **Duración:** 3–5 minutos.
- **Tono:** cálido y tranquilo. Luz dorada de tarde fuera, lámparas cálidas dentro y niebla verdosa en el bosque.
- **Estilo visual:** *pixel art* 3D. Texturas de 64×64 con filtro *Point* sobre geometría *low-poly*, con relieve real gracias a los mapas Normal y AO horneados.

## 2. Controles

| Acción | Teclado y ratón | Mando |
|---|---|---|
| Moverse | WASD / flechas | Stick izquierdo |
| Mirar | Ratón | Stick derecho |
| Correr | Shift izquierdo | Pulsar stick izquierdo |
| Saltar | Espacio | Botón sur |
| Interactuar (puertas, interruptores, aparatos, examinar, leer) | **E** | Botón norte |
| Girar un objeto examinado | Ratón | Stick derecho |
| Dejar el objeto / cerrar la nota | E o Esc | Botón norte |
| Menú de pausa y ajustes de cámara | Esc | — |

**Ajustes de cámara (menú de pausa, se guardan con `PlayerPrefs`):** sensibilidad del ratón (0,05–0,6 °/píxel, por defecto 0,22, antes 0,10), campo de visión (60–90°, por defecto 72), suavizado opcional (0–80 %) e invertir el eje Y. El stick usa una curva de respuesta (exponente 1,6) para tener precisión cerca del centro.

Las acciones están en `Assets/InputSystem_Actions.inputactions` (mapa *Player*) y se usan con el **Input System nuevo** como acciones de proyecto (`InputSystem.actions`). La acción *Interact* no tiene interacción *Hold*, para que la E responda al pulsarla.

## 3. Mapa del nivel

Unidades en metros. La casa mide 20 × 40 m, con el eje Z hacia el norte, y el suelo interior está a y = 0.

```
            N (z = 40)
   ┌──────────────────────────────┐
   │          DORMITORIO          │  ← meta (10, 0, 35)
   │  lámparas (6,32) (14,32)     │
   ├────────────[P]───────────────┤  z = 24,75  Puerta_Dormitorio (10, 24,75)
   │   COCINA          │  BAÑO    │
   │  lámpara (6,20)  [P] (16,20) │  Puerta_Cocina_Bano (12,25, 20)
   ├────────────[P]────┴──────────┤  z = 14,75  Puerta_Sala (10, 14,75)
   │            SALA              │
   │  lámparas (5,5;7,5) (14,5;7,5)│
   └────────────[P]───────────────┘  z = 0,25   Puerta_Principal (10, 0,25)
              porche + arco (z -0,5 a -3,6), 3 escalones
              camino de piedras + 4 farolas (z -4,7 a -15)
              ● inicio del jugador (10, -0,75, -14,5)
            S
```

**Notas (sus coordenadas):** 1 porche (10,9; −0,7), 2 repisa de la chimenea (4,6; 14), 3 encimera de la cocina (5,6; 18,4), 4 lavabo del baño (13,75; 23,55), 5 escritorio del dormitorio (2,45; 33,3). Las notas sin leer tienen un destello de partículas.

**Recorrido:** llegada por el camino → farolas → porche con dos faroles → puerta principal (E) → sala (interruptor junto a la puerta) → puerta de la sala → cocina → baño (puerta lateral) → puerta del dormitorio → **meta**.

**Zonas:**

| Zona | Función | Elementos |
|---|---|---|
| Bosque y claro | Ambientación y límite natural | Terreno de 200 × 200 m con colinas y 260 árboles (pino y frondoso), más densos lejos de la casa |
| Camino | Guía visual hacia la entrada | 15 piedras y 4 farolas con llama parpadeante |
| Porche | Umbral | Arco procedural (Geometry Nodes), barandillas y 2 faroles |
| Sala | Primera habitación | Sofá, sillón, TV encendible, mesa de comedor con taza y jarrón, chimenea de piedra encendida, estantería, alfombra, cuadro, reloj de pared con la hora real y plantas; 2 lámparas |
| Cocina / Baño | Paso intermedio | Cocina con olla (vapor), encimera con grifo, platos y lavadora / ducha y grifo con agua, toalla, inodoro y lavabo |
| Dormitorio | Meta | Cama, mesitas, armario, escritorio con diario, foto antigua, alfombra y cuadro; 2 lámparas |

## 4. Interactividad (C#)

Scripts en `Assets/_Project/Scripts/`:

| Script | Qué hace |
|---|---|
| `FirstPersonController` | `CharacterController` con aceleración, gravedad, salto, carrera, balanceo de cámara y límite de inclinación. Lee *Move*, *Look*, *Jump*, *Sprint* e *Interact* del Input System. Si el foco es el ratón usa grados por píxel; si es un stick, grados por segundo. |
| `Interactable` | Base abstracta con `Prompt` e `Interact()`. Un objeto está al alcance cuando el jugador está dentro de su **Trigger Collider**, por `OnTriggerEnter/Exit` y por solapamiento con `OverlapCapsule`. Entre los objetos al alcance se elige el más centrado en la mirada. |
| `DoorInteraction` | Trigger Collider de 2,2 × 2,5 × 4 m en la puerta. Con **E**, la hoja gira **90° con `Quaternion.Slerp`** alrededor de `DoorPivot`, en la bisagra. Siempre abre **hacia el lado contrario al jugador**: calcula ambos sentidos y elige el que deja la hoja más lejos. Con otra E se cierra. |
| `LightSwitch` | Con E apaga o enciende las *Point Lights* de su habitación y la emisión de las pantallas de las lámparas (`MaterialPropertyBlock` por submaterial). |
| `TorchFlicker` | Parpadeo de llama con ruido Perlin en la intensidad y el alcance de las luces exteriores. |
| `GoalTrigger` | Al entrar en el dormitorio: si faltan notas avisa *"aún faltan N notas"*; con las 5 muestra *"Recorrido completado"* y suena una melodía. |
| `PlayerHUD` | Punto de mira (dorado cuando hay algo interactivo), aviso *"Presiona E para…"*, contador *Notas X / 5*, panel de lectura (papel para notas, oscuro para objetos), mensajes y menú de pausa con los ajustes de cámara (IMGUI). |
| `GameSettings` | Sensibilidad, FOV, suavizado e invertir Y; carga y guarda con `PlayerPrefs`. |
| `ApplianceToggle` | Aparato con E: activa o desactiva partículas, luces, emisión (`MaterialPropertyBlock` en el submaterial `M_Ember`), comportamientos y su sonido en bucle. Lo usan la chimenea (fuego, chispas, humo, luz con `TorchFlicker`), el televisor, la cocina (vapor y quemadores), los dos grifos y la ducha. |
| `TVScreen` | Genera la imagen del televisor por código (`Texture2D` de 64×36: paisaje, mar y carta de ajuste, con estática al cambiar de canal) y tiñe la luz de la pantalla con el color medio. |
| `Inspectable` | E coge el objeto y lo pone delante de la cámara; el ratón lo gira; se muestra su descripción; E o Esc lo devuelven a su sitio. Mientras tanto el jugador no se mueve (`IModalView`). |
| `NoteCollectible` | Nota que se lee en pantalla. Lleva la cuenta de notas encontradas (estática) y apaga su destello al leerla. |
| `ClockHands` | Mueve las agujas del reloj de pared con la hora del sistema y hace tic cada segundo. |
| `PlayerFootsteps` / `AmbientAudio` | Pisadas sincronizadas con el balanceo de cámara (madera o hierba según el suelo, por raycast) y ambiente del bosque más bajo dentro de la casa. |

**Prefabs nuevos (Fase 5):** `PF_Fireplace`, `PF_FireLogs`, `PF_TVScreen`, `PF_Burners`, `PF_Pot`, `PF_Faucet`, `PF_ShowerHead`, `PF_Mug`, `PF_Vase`, `PF_Book`, `PF_PhotoFrame`, `PF_Note`, `PF_Rug`, `PF_Painting`, `PF_Bookshelf`, `PF_PlantPot`, `PF_Plates`, `PF_Towel` y `PF_WallClock`.

**Prefabs:** `PF_Player`, `PF_Door_Main` (marco, `DoorPivot` con `Rigidbody` cinemático, hoja, manija y trigger), `PF_Switch`, `PF_Lantern`, `PF_Lamppost`, `PF_Goal_Trigger`, `PF_Tree_Pine` y `PF_Tree_Round`.

## 5. Iluminación y presentación

- **Sol** (*Directional Light*): tarde desde el suroeste, color cálido (1, 0,87, 0,70), intensidad 1,6 y sombras suaves.
- **Cielo y ambiente:** *skybox* procedural propio (`M_Skybox`), luz ambiental *Trilight* y niebla exponencial² (0,013) que oculta el borde del terreno.
- **Interiores:** 6 *Point Lights* cálidas con sombras suaves, una o dos por habitación, cada una con su lámpara y su interruptor.
- **Fuentes vivas:** luz de la chimenea con parpadeo (sombras suaves), luz azulada del televisor que sigue el color de la imagen y brillo de los quemadores. Dos lámparas interiores dejaron de proyectar sombras para que quepan en el atlas.
- **Exteriores:** 6 *Point Lights* color fuego con `TorchFlicker`, en los faroles del porche y las farolas.
- **Reflection Probes:** una por habitación, horneada y con *box projection*.
- **Global Volume** (`VP_CasaBosque`): **Bloom** (umbral 1, intensidad 0,8), **Tonemapping ACES**, **Color Adjustments** (exposición +0,35, contraste 12, saturación 6), White Balance y Vignette.
- **Sustitución del graybox:** el plano temporal se reemplazó por un terreno con colinas, césped *pixel art* (`M_Grass` con el Shader Graph) y bosque.

## 6. Sonido

Todos los sonidos (21 WAV en `Assets/_Project/Audio`) se **sintetizan por código** en `CasaBosqueFase5.cs`, sin descargas: ruido filtrado, osciladores y envolventes. Pisadas de madera y de hierba (3 variantes cada una), crujido y golpe de puerta, clic de interruptor, bucles de fuego (con chasquidos), agua, hervor, televisor y bosque (viento y pájaros), encendido de la cocina, papel, coger y dejar objetos, tic del reloj y campanitas al encontrar notas y al completar. Los bucles cruzan el final con el principio para no hacer clic. Los sonidos de los objetos son 3D (atenuación lineal).

## 7. Pipeline técnico por fase

**Fase 1 — Pipeline y blocking.** Proyecto URP con estructura `_Project/`, Git con LFS (`*.blend` bloqueable). Blocking con **ProBuilder** (`SC_Blockout`, 20 bloques) exportado a OBJ e importado en Blender como referencia (colección REF).

**Fase 2 — Modelado modular (Blender).** Kit de muros, pilares, suelos, techos y tejado, más muebles e interactivos. Puerta con el pivote en la bisagra. **Geometry Nodes** para el arco (`GN_Arch`) y las cornisas (`GN_Cornice`), **Asset Browser** y `on_scene_load.py`.

**Fase 3 — Texturizado PBR.**
- UVs del kit en caja a escala de mundo (0,5 UV/m, tiling 1).
- La puerta tiene UVs únicos (*smart project* 15°, estiramiento 1,0).
- Horneado *selected-to-active* en Cycles desde *high-poly*. Puerta: 6 paneles en relieve y marco biselado, con mapas BaseColor, Normal y AO a 1024 px. Kit: mapas Normal y AO repetibles a 512 px por material (`Tools/Blender/fase3_*.py`).
- Importación en Unity: Normal como *Normal Map* y AO como *Non-Color* (sRGB desactivado).
- Shader Graph **`SG_PBR_Detail`**: Base Map con *Tiling & Offset*, Normal con escala, Occlusion, Metallic y Smoothness, Emission y opacidad (*Alpha* con *Surface Type* transparente para el vidrio). Los 11 materiales del kit lo usan, igual que `M_Grass`, `M_Leaves` y `M_Pine`.

**Fase 4 — Interactividad y presentación.** Scripts del apartado 4, iluminación del apartado 5 y árboles *low-poly* modelados en Blender (pino de 66 triángulos y frondoso de 84). Todo el montaje es reproducible con el menú **CasaBosque/Fase 4** (`CasaBosqueFase4.cs`).

**Fase 5 — Vida en el interior.** 21 props modelados en Blender con `Tools/Blender/fase5_props.py` (texturas *pixel art* de 64×64 generadas por código), 10 materiales nuevos con el Shader Graph y 5 de partículas, prefabs, montaje del grupo `Vida_Interior`, sonidos sintetizados y ajustes de cámara. Reproducible con el menú **CasaBosque/Fase 5** (`CasaBosqueFase5.cs`). La chimenea del tejado se movió sobre la chimenea de la sala.

## 8. Pruebas

Prueba automática en Play Mode (`CasaBosquePlayTest.cs`, que simula el teclado con el Input System):

| Prueba | Resultado |
|---|---|
| W durante 1,5 s | El jugador avanza 4,68 m y se mantiene en el suelo |
| Mirar la puerta principal desde el porche | Aviso *"Presiona E para abrir la puerta"* |
| E en la puerta | Se abre unos 86° a los 1,8 s (Slerp hacia 90°), hacia dentro, lejos del jugador |
| E en el interruptor de la sala | Se apagan las 2 de 2 luces |
| Entrar al dormitorio sin notas | *"aún faltan 5 notas"* (no se completa) |
| E en la chimenea | Se apaga: partículas, luz y sonido |
| E en el televisor | Se enciende: imagen animada, luz y sonido |
| E en la cocina | Se enciende: vapor, luz de quemadores y hervor |
| Examinar la taza | Vista modal, la taza a 0,34 m de la cámara; al soltarla vuelve exactamente a su sitio |
| Leer las 5 notas | Contador 5 / 5 |
| Entrar al dormitorio con las 5 notas | *"Recorrido completado"* |
| Rendimiento en el editor | ~298 FPS |

**Builds ejecutables** (0 errores):

| Plataforma | Archivo | Tamaño | Menú |
|---|---|---|---|
| macOS | `Builds/macOS/CasaBosque.app` | 87,3 MB | **CasaBosque/Build macOS** |
| Windows (x64, Mono) | `Builds/Windows/CasaBosque.exe`, entregado como `Builds/CasaBosque_Windows.zip` | 112,7 MB (zip de 44 MB) | **CasaBosque/Build Windows** |

La versión de macOS se arrancó sin excepciones. La de Windows se compiló desde el Mac con el módulo *Windows Build Support (Mono)*; para jugarla se descomprime el .zip y se abre `CasaBosque.exe`.

## 9. Versión de Unity

El enunciado sugiere Unity 6.3 LTS. El proyecto se creó y se mantuvo en **Unity 6000.6.7f1**, que es la versión que ya tenía instalada el equipo. Bajar de versión con un proyecto URP ya configurado obliga a reimportar todo y puede romper la serialización de los *assets* (Shader Graph, *Volume Profiles*, prefabs). Todo lo que pide el proyecto (URP, Shader Graph, ProBuilder, Input System y *Volume*) funciona igual en 6000.6, y los builds de macOS y Windows se generan sin errores.

## 10. Evidencias

- Fase 1: `Docs/Evidencias_Fase1/` (blocking en ProBuilder).
- Fase 2: `Docs/Evidencias_Fase2/` (kit, pivote de la puerta y Geometry Nodes).
- Fase 3: `Docs/Evidencias_Fase3/` (*high-poly* y mapas horneados de la puerta, materiales en Unity).
- Fase 4: `Docs/Evidencias_Fase4/` (llegada, porche, puerta abierta, sala iluminada, dormitorio y vista general).
- Fase 5: `Docs/Evidencias_Fase5/` (chimenea, TV, cocina, ducha, dormitorio, comedor, reloj y estantería).

![Llegada](Evidencias_Fase4/01_llegada_desde_el_camino.png)
![Puerta abierta](Evidencias_Fase4/03_puerta_principal_abierta.png)
![Sala](Evidencias_Fase4/04_sala_luces_interiores.png)
![Vista general](Evidencias_Fase4/06_vista_general.png)
![Chimenea](Evidencias_Fase5/02_chimenea_encendida.png)
![Televisor](Evidencias_Fase5/03_television.png)
![Cocina](Evidencias_Fase5/04_cocina_olla_y_grifo.png)
