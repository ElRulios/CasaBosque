# Level Design Document — *Casa en el bosque*

Proyecto semestral de Animación 3D · Escena modular explorable en primera persona
Motor: **Unity 6000.6.7f1 (URP 17.6)** · Modelado: **Blender 5.2.5** · Escena: `Assets/Scenes/SC_Casa_Level01.unity`

---

## 1. Concepto

Una casa de madera aislada en un claro del bosque, al atardecer. El jugador llega por un camino de piedras iluminado por farolas, sube al porche, abre la puerta y recorre la casa: sala, cocina, baño y dormitorio. Cada habitación tiene una lámpara con su interruptor. El recorrido termina en el dormitorio (meta).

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
| Interactuar (puertas, interruptores) | **E** | Botón norte |
| Liberar el cursor (pausa) | Esc (clic para volver) | — |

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

**Recorrido:** llegada por el camino → farolas → porche con dos faroles → puerta principal (E) → sala (interruptor junto a la puerta) → puerta de la sala → cocina → baño (puerta lateral) → puerta del dormitorio → **meta**.

**Zonas:**

| Zona | Función | Elementos |
|---|---|---|
| Bosque y claro | Ambientación y límite natural | Terreno de 200 × 200 m con colinas y 260 árboles (pino y frondoso), más densos lejos de la casa |
| Camino | Guía visual hacia la entrada | 15 piedras y 4 farolas con llama parpadeante |
| Porche | Umbral | Arco procedural (Geometry Nodes), barandillas y 2 faroles |
| Sala | Primera habitación | Sofá, sillón, mueble de TV y mesa de comedor; 2 lámparas |
| Cocina / Baño | Paso intermedio | Cocina, encimera y lavadora / ducha, inodoro y lavabo |
| Dormitorio | Meta | Cama, mesitas, armario y escritorio; 2 lámparas |

## 4. Interactividad (C#)

Scripts en `Assets/_Project/Scripts/`:

| Script | Qué hace |
|---|---|
| `FirstPersonController` | `CharacterController` con aceleración, gravedad, salto, carrera, balanceo de cámara y límite de inclinación. Lee *Move*, *Look*, *Jump*, *Sprint* e *Interact* del Input System. Si el foco es el ratón usa grados por píxel; si es un stick, grados por segundo. |
| `Interactable` | Base abstracta con `Prompt` e `Interact()`. Un objeto está al alcance cuando el jugador está dentro de su **Trigger Collider**, por `OnTriggerEnter/Exit` y por solapamiento con `OverlapCapsule`. Entre los objetos al alcance se elige el más centrado en la mirada. |
| `DoorInteraction` | Trigger Collider de 2,2 × 2,5 × 4 m en la puerta. Con **E**, la hoja gira **90° con `Quaternion.Slerp`** alrededor de `DoorPivot`, en la bisagra. Siempre abre **hacia el lado contrario al jugador**: calcula ambos sentidos y elige el que deja la hoja más lejos. Con otra E se cierra. |
| `LightSwitch` | Con E apaga o enciende las *Point Lights* de su habitación y la emisión de las pantallas de las lámparas (`MaterialPropertyBlock` por submaterial). |
| `TorchFlicker` | Parpadeo de llama con ruido Perlin en la intensidad y el alcance de las luces exteriores. |
| `GoalTrigger` | Al entrar en el dormitorio muestra *"Has llegado al dormitorio. Recorrido completado."* |
| `PlayerHUD` | Punto de mira (dorado cuando hay algo interactivo), aviso *"Presiona E para…"*, ayuda de controles durante 10 s, mensajes y pantalla de pausa. |

**Prefabs:** `PF_Player`, `PF_Door_Main` (marco, `DoorPivot` con `Rigidbody` cinemático, hoja, manija y trigger), `PF_Switch`, `PF_Lantern`, `PF_Lamppost`, `PF_Goal_Trigger`, `PF_Tree_Pine` y `PF_Tree_Round`.

## 5. Iluminación y presentación

- **Sol** (*Directional Light*): tarde desde el suroeste, color cálido (1, 0,87, 0,70), intensidad 1,6 y sombras suaves.
- **Cielo y ambiente:** *skybox* procedural propio (`M_Skybox`), luz ambiental *Trilight* y niebla exponencial² (0,013) que oculta el borde del terreno.
- **Interiores:** 6 *Point Lights* cálidas con sombras suaves, una o dos por habitación, cada una con su lámpara y su interruptor.
- **Exteriores:** 6 *Point Lights* color fuego con `TorchFlicker`, en los faroles del porche y las farolas.
- **Reflection Probes:** una por habitación, horneada y con *box projection*.
- **Global Volume** (`VP_CasaBosque`): **Bloom** (umbral 1, intensidad 0,8), **Tonemapping ACES**, **Color Adjustments** (exposición +0,35, contraste 12, saturación 6), White Balance y Vignette.
- **Sustitución del graybox:** el plano temporal se reemplazó por un terreno con colinas, césped *pixel art* (`M_Grass` con el Shader Graph) y bosque.

## 6. Pipeline técnico por fase

**Fase 1 — Pipeline y blocking.** Proyecto URP con estructura `_Project/`, Git con LFS (`*.blend` bloqueable). Blocking con **ProBuilder** (`SC_Blockout`, 20 bloques) exportado a OBJ e importado en Blender como referencia (colección REF).

**Fase 2 — Modelado modular (Blender).** Kit de muros, pilares, suelos, techos y tejado, más muebles e interactivos. Puerta con el pivote en la bisagra. **Geometry Nodes** para el arco (`GN_Arch`) y las cornisas (`GN_Cornice`), **Asset Browser** y `on_scene_load.py`.

**Fase 3 — Texturizado PBR.**
- UVs del kit en caja a escala de mundo (0,5 UV/m, tiling 1).
- La puerta tiene UVs únicos (*smart project* 15°, estiramiento 1,0).
- Horneado *selected-to-active* en Cycles desde *high-poly*. Puerta: 6 paneles en relieve y marco biselado, con mapas BaseColor, Normal y AO a 1024 px. Kit: mapas Normal y AO repetibles a 512 px por material (`Tools/Blender/fase3_*.py`).
- Importación en Unity: Normal como *Normal Map* y AO como *Non-Color* (sRGB desactivado).
- Shader Graph **`SG_PBR_Detail`**: Base Map con *Tiling & Offset*, Normal con escala, Occlusion, Metallic y Smoothness, Emission y opacidad (*Alpha* con *Surface Type* transparente para el vidrio). Los 11 materiales del kit lo usan, igual que `M_Grass`, `M_Leaves` y `M_Pine`.

**Fase 4 — Interactividad y presentación.** Scripts del apartado 4, iluminación del apartado 5 y árboles *low-poly* modelados en Blender (pino de 66 triángulos y frondoso de 84). Todo el montaje es reproducible con el menú **CasaBosque/Fase 4** (`CasaBosqueFase4.cs`).

## 7. Pruebas

Prueba automática en Play Mode (`CasaBosquePlayTest.cs`, que simula el teclado con el Input System):

| Prueba | Resultado |
|---|---|
| W durante 1,5 s | El jugador avanza 4,68 m y se mantiene en el suelo |
| Mirar la puerta principal desde el porche | Aviso *"Presiona E para abrir la puerta"* |
| E en la puerta | Se abre unos 86° a los 1,8 s (Slerp hacia 90°), hacia dentro, lejos del jugador |
| E en el interruptor de la sala | Se apagan las 2 de 2 luces |
| Entrar al dormitorio | Aparece el mensaje de la meta |
| Rendimiento en el editor | ~285 FPS |

**Build ejecutable:** `Builds/macOS/CasaBosque.app` (86,8 MB, 0 errores; se arranca y se juega sin excepciones). Se genera con el menú **CasaBosque/Build macOS**.

## 8. Versión de Unity

El enunciado sugiere Unity 6.3 LTS. El proyecto se creó y se mantuvo en **Unity 6000.6.7f1**, que es la versión que ya tenía instalada el equipo. Bajar de versión con un proyecto URP ya configurado obliga a reimportar todo y puede romper la serialización de los *assets* (Shader Graph, *Volume Profiles*, prefabs). Todo lo que pide el proyecto (URP, Shader Graph, ProBuilder, Input System y *Volume*) funciona igual en 6000.6, y el build se genera sin errores.

## 9. Evidencias

- Fase 1: `Docs/Evidencias_Fase1/` (blocking en ProBuilder).
- Fase 2: `Docs/Evidencias_Fase2/` (kit, pivote de la puerta y Geometry Nodes).
- Fase 3: `Docs/Evidencias_Fase3/` (*high-poly* y mapas horneados de la puerta, materiales en Unity).
- Fase 4: `Docs/Evidencias_Fase4/` (llegada, porche, puerta abierta, sala iluminada, dormitorio y vista general).

![Llegada](Evidencias_Fase4/01_llegada_desde_el_camino.png)
![Puerta abierta](Evidencias_Fase4/03_puerta_principal_abierta.png)
![Sala](Evidencias_Fase4/04_sala_luces_interiores.png)
![Vista general](Evidencias_Fase4/06_vista_general.png)
