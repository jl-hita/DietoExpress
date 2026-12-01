# Asignación semanal de volumen y accesorios — motor 0.10.0

## Alcance

`TrainingProgramVolumeAllocator` reemplaza la asignación uniforme de series y la descarga automática fija cada cuarta semana. Se ejecuta después de seleccionar ejercicios aprobados/propios compatibles y antes de validar y persistir el borrador. No publica ni aplica planes por sí solo.

## Cómo distribuye las series

1. La dosis inicial depende del objetivo y del patrón. El asignador añade series de una en una según el déficit efectivo y el tiempo disponible. En fuerza, todos los ejercicios —incluido el básico principal— comparten un máximo de tres series de trabajo; en hipertrofia y condición general se conserva el techo interno de cinco. El básico principal recibe prioridad de selección/asignación y orden, no una excepción de cinco series.
2. Los objetivos de hipertrofia son rangos semanales, no mínimos rígidos: principiante 8–12 (objetivo central 10), intermedio 10–16 (central 13) y avanzado 12–20 (central 16). La tolerancia predeterminada es, respectivamente, ±2, ±3 y ±4 series. Un objetivo explícito del profesional usa ±2; por ejemplo, 20 significa un rango aceptable de 18–22. La prioridad muscular desplaza el objetivo central en dos series por nivel, con un máximo predeterminado de 20; los objetivos priorizados también usan ±2. El extremo superior no se convierte en obligación. Los isquiotibiales conservan un objetivo central equivalente al 75 % del objetivo base (mínimo dos series), con la tolerancia por experiencia correspondiente; compiten con el mismo peso de asignación que los demás grupos principales. El profesional puede fijar un objetivo explícito mayor o elevar la prioridad.
3. Los objetivos se expresan en series con estímulo hipertrófico efectivo estimado. Una serie cuenta completa para cada músculo que recibe una contribución dinámica relevante; no se aplica un crédito universal de 0,5 a todo músculo secundario. La categoría anatómica primaria/secundaria se conserva para trazabilidad, pero no determina por sí sola el cómputo.
4. TrainingExerciseStimulus contiene una auditoría conservadora por ID de ejercicio para las contribuciones secundarias relevantes del catálogo curado. Por defecto solo cuentan los músculos primarios. Se incluyen como contribuciones efectivas secundarias, cuando están declaradas en el catálogo, los tríceps en presses, los bíceps en remos/jalones/dominadas y dorsales en remos cuando aparecen como secundarios, cuádriceps y glúteos en variantes de sentadilla/prensa/zancada, glúteos e isquiotibiales en bisagras, y espalda alta en reverse fly/face pull. No se cuentan como series hipertróficas la estabilización, la participación incidental ni el agarre estático.
5. Cada nueva serie se asigna al ejercicio que más reduce el déficit relativo de los músculos que reciben estímulo efectivo según la auditoría. Un compuesto puede contribuir a varios grupos a la vez; no se duplican series dentro del mismo músculo por aparecer en las dos listas anatómicas.
6. El generador permite preferencias por grupo muscular. El campo histórico TargetWeeklyPrimarySets se conserva por compatibilidad de API, pero su valor se interpreta ahora como objetivo central de series efectivas estimadas, no como cuota exclusiva de músculos primarios. Los objetivos explícitos prevalecen sobre la prioridad.
7. La asignación se recalcula por semana y respeta la duración máxima de cada sesión. En hipertrofia no se reducen silenciosamente los objetivos por tener poco tiempo: se informa de la dosis alcanzada y de si queda por debajo del rango. Para fuerza y condición general se mantienen objetivos conservadores: bíceps/tríceps reciben la mitad del objetivo base e isquiotibiales el 75 % (mínimo dos series); los abdominales no tienen objetivo directo predeterminado y solo se incorporan si el profesional los prioriza explícitamente. Los nuevos rangos no se aplican a los objetivos conservadores de fuerza/condición general.
8. Los grupos menores o especializados (p. ej. tibial anterior, manguito rotador, aductores, abductores, flexores de cadera y oblicuos) no reciben automáticamente una cuota general de hipertrofia. Se entrenan directamente cuando el objetivo, la prioridad profesional y el contexto lo justifican.

## Fundamento y límites de la evidencia

Referencia principal: Currier BS et al. (2026), ACSM Position Stand, *Resistance Training Prescription for Muscle Function, Hypertrophy, and Physical Performance in Healthy Adults: An Overview of Reviews*, DOI [10.1249/MSS.0000000000003897](https://doi.org/10.1249/MSS.0000000000003897).

El Position Stand sintetiza 137 revisiones sistemáticas y más de 30.000 participantes. Para hipertrofia, identifica una relación dosis-respuesta y una mejora con volúmenes de al menos 10 series semanales; el análisis discute rendimientos decrecientes aproximadamente a partir de 18–20 series semanales. No define un mínimo universal obligatorio, no prescribe rangos diferentes por experiencia y no afirma que cada músculo deba recibir 20 series. Los rangos de DietoExpress son una política inicial de producto informada por esa evidencia, no una tabla oficial de ACSM.

La distinción de estímulo por ejercicio también es una decisión de programación, no una equivalencia fisiológica cuantificada por el Position Stand. Se evita atribuir un porcentaje fijo a toda participación secundaria. El mapeo es deliberadamente conservador y debe revisarse si se añaden ejercicios o cambian sus metadatos.

## Limitaciones explícitas

- La calidad de la asignación depende de los músculos primarios/secundarios revisados en el catálogo. Un metadato ausente no se infiere desde el nombre.
- El factor de contribución secundaria no modela longitud muscular, perfil de resistencia, biomecánica individual ni proximidad real al fallo.
- Los objetivos de dosis no sustituyen una evaluación individual de tolerancia, dolor, recuperación, preferencias o adherencia.
- La duración es una estimación y puede variar según descansos reales, preparación, ocupación del material y nivel técnico.
- El asignador no diagnostica ni decide por sí mismo una descarga clínica. El borrador requiere revisión profesional.

## Adaptación de volumen futuro

La adaptación usa los registros estructurados por ejercicio/serie (exercise_feedback) y la prescripción de esa sesión para recuperar el ID estable, series planificadas/realizadas, motivo de series omitidas y RIR objetivo/real. Se inspeccionan hasta las 12 sesiones registradas más recientes del plan y se agrupan las tres exposiciones más recientes de cada ejercicio.

El motor TrainingExerciseVolumeAdapter propone revisar una reducción de una serie únicamente cuando:
- En al menos dos de las tres exposiciones recientes hay series omitidas por fatiga o el RIR medio real queda al menos una repetición por debajo del objetivo.
- La exposición más reciente todavía muestra esa señal; no mantiene recortes cuando el problema parece haberse resuelto.
- El ejercicio tiene más de una serie prescrita.

El motor no interpreta falta de tiempo, material, enfermedad o motivación como evidencia de que el ejercicio tenga demasiado volumen. El dolor produce PauseAndReview, nunca una reducción ordinaria: debe revisarse el ejercicio y la seguridad antes de reanudarlo. Una exposición incompleta no cuenta como sesión completada para esta evaluación. Las sesiones con resultado `partial` o `not_completed` no cuentan como exposición completada. Para usar el RIR medio deben estar registrados los valores RIR de todas las series de trabajo completadas; un dato parcial o ausente se trata como desconocido, nunca se extrapola.

Si una de las sesiones recientes no contiene una prescripción estructurada válida, la evaluación se bloquea: no se reutilizan exposiciones antiguas como si fueran las tres más recientes. Si una sesión sí tiene prescripción pero falta feedback de un ejercicio, ese ejercicio recibe una exposición neutral desconocida; nunca se interpreta como fatiga.

Las adaptaciones pequeñas y reversibles de esta ruta se aplican automáticamente cuando la política y sus cooldowns lo permiten; no requieren una aprobación previa por cada propuesta. Cada aplicación se registra en `training_adaptation_proposals` como aprobada, sin usuario revisor y con una nota `auto:<kind>`, visible para el profesional y revisable/deshacible. Si no se modifica ninguna sesión futura, la transacción se revierte y la propuesta permanece pendiente.

La reducción por ejercicio cambia una serie únicamente en IDs estables que muestran fatiga repetida y durante un máximo de las tres próximas exposiciones futuras planificadas por ejercicio. La restauración requiere evidencia positiva: las tres exposiciones recientes deben estar completadas, registrar todas las series de trabajo, conservar la dosis original y mostrar un RIR medio igual o superior al objetivo en cada exposición. La ausencia de RIR no equivale a haber cumplido el esfuerzo previsto. La restauración recupera una sola serie, nunca supera la dosis original y está limitada a las tres próximas sesiones elegibles.

La adaptación global puede elevar una repetición en reserva o pausar la progresión durante las próximas sesiones. La descarga es reactiva: las tres últimas sesiones deben mostrar cada una al menos una señal de estrés y, en conjunto, deben aparecer al menos dos tipos distintos entre recuperación insuficiente, RPE de sesión ≥9 y series incompletas por fatiga. Las series omitidas por tiempo, equipamiento, motivación u otras causas externas no cuentan como señal de exceso de volumen; las sesiones afectadas por enfermedad se excluyen del disparador de descarga. Si se cumplen los criterios y han pasado al menos 28 días desde la última descarga, el sistema aplica una semana conservadora (mitad de series, RIR +2) a las sesiones futuras elegibles. No existe un calendario fijo de descargas.

Los ajustes por feedback muscular posterior (+1/-1 serie) se limitan a una sesión futura por cambio y respetan el cooldown de 14 días. El dolor y la reorganización del calendario nunca se aplican automáticamente: permanecen pendientes de revisión profesional. Las aplicaciones automáticas quedan auditadas y el profesional puede revisarlas o deshacerlas.

Los requisitos de dos de tres exposiciones, la diferencia de 1 RIR, los tres registros de estrés, los cooldowns y los límites de series/sesiones son heurísticas operativas conservadoras, no umbrales clínicos ni prescripciones de ACSM.
## Accesorios opcionales — motor 0.10.0

Los patrones básicos se seleccionan primero. Después, el generador puede añadir accesorios opcionales con patrón `Accessory` para cubrir déficits de grupos musculares primarios que los ejercicios base no cubren suficientemente. No son obligatorios: si el catálogo no ofrece un accesorio aprobado/propio compatible, el plan sigue generándose y comunica la cobertura insuficiente.

- Se construyen primero todas las sesiones base de la semana. Después se seleccionan accesorios con visibilidad del trabajo compuesto de todos los días, evitando que una sesión temprana añada aislamiento antes de conocer la dosis de las sesiones posteriores. No sustituyen sentadilla, bisagra, empujes ni tracciones.
- La selección considera el déficit de series primarias, el grupo corporal de la sesión (superior/inferior), el material, objetivo, experiencia y exclusiones. La prioridad del catálogo solo desempata opciones compatibles; no es una puntuación de calidad. Para ordenar déficits se ponderan los grupos musculares principales con peso 1 y los grupos estabilizadores/menores con 0,6; es una heurística de producto explícita, no una equivalencia fisiológica validada ni una recomendación de ACSM.
- Los huecos escalan con la duración: uno hasta 40 min, dos hasta 65 min y tres por encima; FullBody puede disponer de un cuarto hueco en sesiones largas. En hipertrofia, las sesiones superiores pueden añadir un hueco para aislamientos directos de deltoides laterales, bíceps y tríceps. Se omiten si no caben dentro del límite temporal.
- Un accesorio puede repetirse en días distintos si sigue existiendo déficit; no se duplica dentro de una misma sesión. El asignador reparte las series entre sesiones con menor volumen local para evitar concentrarlas en el primer día.
- El informe avisa cuando la estimación de volumen efectivo supera 20 series semanales por grupo muscular. Es un umbral conservador de revisión del producto, no un límite fisiológico ni una cifra prescrita por ACSM; el cálculo secundario sigue siendo una heurística.
- Prescripción inicial de 10–15 repeticiones (8–15 en fuerza), RIR 3 en principiantes y 2 en los demás, con 90 s de descanso. Son valores operativos iniciales, no rangos óptimos establecidos por ACSM.
- El patrón se puede asignar desde la gestión/revisión del catálogo. El enriquecimiento RepDB puede proponerlo de forma determinista para elevaciones laterales, extensiones de cuádriceps, curls, aperturas y aislamientos similares; sigue siendo metadato pendiente de revisión humana cuando corresponde. Una migración de inicio reclasifica los registros RepDB que todavía conservan metadatos automáticos antiguos, siempre que sigan intactos (prioridad automática 55 y autor automático); no sobrescribe decisiones profesionales ni ejercicios propiedad de profesionales.

La evaluación automática incluye ahora extensiones de cuádriceps, curl femoral, elevaciones laterales, curl de bíceps, extensión de tríceps, gemelos, aperturas y abducción de cadera. Los resultados deben analizarse por grupo muscular y duración, no solo por éxito estructural.

## Pruebas

`TrainingProgramVolumeAllocatorTests` cubre el estímulo efectivo auditado por ejercicio, exclusión de co-contracción incidental, rangos de hipertrofia, objetivos/prioridades, determinismo, límites de series, duración y preferencias inválidas. `TrainingProgramGeneratorTests` cubre estabilidad de dosis entre semanas, cobertura y matriz de objetivo/experiencia/días/duración. `TrainingAdaptationReviewWorkflowTests` comprueba que no se aplican recortes globales y que los ejercicios compuestos no se alteran si alguno de sus grupos no está seleccionado.


## Auditoría con catálogo RepDB real — ejecución 06/11/2026 (artefacto detallado v2)

La ejecución CI #42187931616, asociada exactamente al commit `6944a4b6620c099809cb429f2cab455f20fd4c8c`, evaluó el catálogo aislado tras importar y ejecutar la autocuración real. El artefacto `training-generator-evaluation` contiene el informe matricial y el informe de catálogo real con el detalle de sesiones, ejercicios y series por músculo.

- 301 ejercicios RepDB importados; 214 aprobados y disponibles como candidatos.
- 81/81 escenarios generados sin errores estructurales (27 combinaciones por objetivo, experiencia, días y presupuesto).
- 2.244 advertencias acumuladas: 1.892 déficits frente a objetivos orientativos de series primarias, 324 avisos de ausencia de cobertura en metadatos y 28 avisos de volumen efectivo estimado alto. Las advertencias se repiten por semana; no equivalen a 2.244 defectos independientes.
- Presupuesto de duración: para 35 min, máximo estimado 35; para 60 min, máximo 60; para 90 min, máximo 88. Todos los escenarios respetaron el límite. Algunos planes de 90 min terminan bastante antes porque el presupuesto es un máximo y el motor no debe rellenarlo artificialmente.
- La cobertura primaria de aductores, abductores, tibial anterior y manguito rotador falta en los 81 escenarios. Es una carencia persistente del catálogo/selección actual, no una obligación de añadir aislamiento de esos grupos a todas las rutinas. Debe mantenerse visible y resolverse solo cuando haya ejercicios aprobados, apropiados y útiles.
- Los déficits de series más frecuentes aparecen en espalda alta, erectores espinales, flexores de cadera, cuádriceps, tríceps, pecho y femorales. Son objetivos orientativos del motor, no mínimos universales de ACSM; deben revisarse junto a la dosis real, frecuencia, ejercicios y tiempo.
- El informe v2 permite auditar series primarias y exposiciones secundarias por semana, además de cada sesión con nombre/ID de ejercicio, series, repeticiones y músculos. Se identificaron 55 ejercicios distintos en el conjunto de escenarios, con básicos cargables como press banca/Smith, jalones, remos, prensa, bisagras y aislamientos de máquina/cable cuando son compatibles.

La evaluación confirma que 81/81 estructural no basta. La revisión debe considerar calidad de la selección, déficits persistentes, distribución entre sesiones, dosis y duración; no se debe optimizar para eliminar advertencias a costa de añadir volumen o ejercicios sin justificación.
 
### Corrección de selección por prioridad

Se ha detectado que muchos ejercicios empataban en prioridad y el desempate alfabético por ID podía seleccionar variantes asistidas, bandas o peso corporal antes que alternativas más progresables. La nueva curation de prioridad es una heurística de producto explícita:

- Favorece movimientos básicos cargables y medibles cuando son compatibles (p. ej. press, jalón, remo, sentadilla/prensa y bisagra).
- Favorece aislamientos con carga externa o máquina/cable frente a variantes de banda o peso corporal cuando compiten por el mismo déficit.
- No excluye automáticamente ejercicios de peso corporal o bandas; siguen siendo opciones válidas cuando el contexto lo requiere.
- Solo modifica aprobaciones automáticas RepDB; conserva intactas las decisiones manuales de profesionales.
- Las prioridades no representan una jerarquía científica universal ni sustituyen la revisión de metadatos y selección.

La auditoría debe repetirse con el artefacto detallado después de esta corrección. No se considera superada por el mero 81/81 estructural: hay que revisar los déficits, la selección concreta, el presupuesto temporal y la cobertura real del catálogo.


## Auditoría anatómica y prioridad del catálogo — bloqueo P1 (06/11/2026)

La evaluación con catálogo real selecciona 55 IDs distintos en sus 81 escenarios, sobre un catálogo de 214 candidatos aprobados. La aprobación automática actual no equivale a una validación anatómica individual: `RepDbExerciseAutoReviewer` traduce los campos `primary_muscles` y `secondary_muscles` de RepDB y asigna prioridad mediante reglas de texto/patrón; no constituye una revisión biomecánica por ejercicio.

La primera comprobación del catálogo fuente ya detecta inconsistencias entre variantes de sentadilla:
- `squat` (sentadilla trasera con barra) declara glúteo mayor y cuádriceps como principales, y erectores espinales e isquiotibiales como secundarios; no incluye aductores.
- `barbell-box-squat`, `squat-hold` y `squat-pulse` sí incluyen aductores secundarios.
- `db-squat` tampoco los incluye.
- `db-goblet-squat` sí incluye aductores secundarios.

Esto no demuestra que todas las variantes deban tener exactamente la misma lista: la profundidad, la postura, el apoyo y la mecánica cambian la contribución muscular. Sí demuestra que no debemos aceptar sin revisión las etiquetas del proveedor ni trasladarlas directamente al cómputo de volumen.

Criterio de auditoría pendiente:
1. Revisar individualmente los 214 candidatos aprobados que puede utilizar el generador; empezar por los 55 IDs observados en las evaluaciones y continuar con el resto.
2. Asignar prioridad de selección por utilidad para fuerza/hipertrofia general, capacidad de sobrecarga y progresión, estabilidad, facilidad de aprendizaje y redundancia; no por popularidad ni por coincidencia de palabras.
3. Revisar músculos principales/secundarios por ejecución concreta. Un secundario solo debe incluirse si recibe una contribución dinámica relevante y suficiente; si la recibe, cuenta como serie completa. No añadir estabilizadores menores por defecto.
4. Separar metadatos anatómicos del rol del ejercicio (básico, variante, aislamiento, accesorio, regresión/técnica). No excluir automáticamente aislamientos útiles ni variantes con peso corporal cuando tengan una función clara.
5. Añadir correcciones explícitas y versionadas por ID, con pruebas de regresión que impidan que una actualización de RepDB sobrescriba la curación local.
6. Repetir la evaluación de los 81 escenarios y comparar selección, cobertura y volumen antes/después.

La prioridad actual de `GetSelectionPriority` es una heurística de texto/patrón, no una valoración manual completa por ID. Por tanto, **la auditoría del catálogo es bloqueante para dar P1 por terminado**.

Acceso de auditoría: el propietario ha confirmado que dispone de permiso para exportar el catálogo. Se habilita `GET /api/exercise-catalog/export`, restringido a `superadmin`, que devuelve todos los registros (aprobados, pendientes, rechazados y contribuciones profesionales), los campos normalizados/revisados y el `source_payload` original. La exportación incluye contadores por estado y total devuelto. No debe publicarse sin autenticación ni utilizarse como API pública; el permiso de exportación confirmado se limita a esta auditoría controlada.


### Exportación completa para la auditoría anatómica

- Endpoint: `GET /api/exercise-catalog/export`.
- Autorización: rol `superadmin` obligatorio; la ruta no está disponible para profesionales ordinarios.
- Incluye todos los estados y los metadatos originales y curados para poder comparar el dato de origen con la corrección local.
- La descarga debe realizarse desde un entorno autorizado y conservarse como material de trabajo de auditoría, no publicarse ni redistribuirse.
- La auditoría debe abarcar los 214 candidatos aprobados y registrar por separado el resto de registros del catálogo; no se debe confundir “todo el catálogo exportado” con “todo el catálogo apto para el generador”.


## Accesorios específicos recuperados de RepDB (06/11/2026)

La revisión del manifiesto público de RepDB (701 ejercicios) detectó dos movimientos de fuerza útiles que la curación anterior podía dejar fuera del conjunto automático:

- `kettlebell-tibialis-raise`: RepDB lo agrupaba en `calf-raise`; el filtro de variantes podía excluirlo por no estar en la lista de elevaciones de gemelos. Se reasigna localmente a `tibialis-raise` y se reconoce como accesorio para dar cobertura específica al tibial anterior.
- `cable-external-rotation`: estaba excluido expresamente pese a ser un aislamiento cargable y específico de rotadores externos del hombro (infraespinoso y redondo menor). Se recupera como accesorio opcional; no sustituye empujes/tracciones ni se prescribe indiscriminadamente.

La máquina de aducción de cadera (`hip-adduction`) también queda identificada como opción de aislamiento útil para aductores. La abducción de cadera ya estaba contemplada. Estos accesorios solo pueden entrar después de los patrones básicos, si el déficit muscular, el material y el tiempo lo justifican.

La corrección no afirma que estos ejercicios falten físicamente en la fuente RepDB: estaban en su manifiesto. Corrige su elegibilidad y clasificación dentro del generador DietoExpress. La comprobación de que existan ya como filas aprobadas en la PostgreSQL desplegada sigue requiriendo ejecutar la exportación administrativa completa.


## Guardas adicionales de calidad — auditoría ACSM 2026

- En el objetivo de fuerza, el asignador automático limita cada ejercicio a un máximo de **3 series** (techo de producto alineado con el resumen práctico oficial de ACSM 2026: cargas ≥80 % 1RM para 2–3 series por ejercicio). El límite aplica por ejercicio, no por grupo muscular; si el objetivo semanal no puede alcanzarse sin superar ese techo, se conserva el déficit como advertencia en vez de concentrar más series en un solo movimiento. Es un techo operativo, no una obligación de prescribir siempre tres series.
- El informe de calidad señala cuando un grupo muscular principal recibe estímulo efectivo en menos de dos días de la semana para planes de fuerza y condición física general. En fuerza, ACSM 2026 identifica una frecuencia de al menos dos sesiones semanales como favorable; la recomendación general citada en el Position Stand incluye los grupos musculares principales en dos o más días. Es una advertencia revisable, no un bloqueo.
- Para hipertrofia no se emite esa alerta: ACSM 2026 no encontró que la frecuencia cambiara la hipertrofia cuando se comparaban programas con volumen; la dosis semanal y su distribución práctica siguen siendo visibles por separado. Una exposición semanal no se etiqueta por sí sola como defecto si el volumen es adecuado y sostenible.
- Una sesión con más de 30 series de trabajo genera una advertencia de densidad para revisión profesional. **30 no es un umbral fisiológico ni una regla de ACSM**: es un control interno para hacer visibles sesiones muy cargadas, revisar fatiga intra-sesión y considerar redistribuir trabajo. No se recortan series automáticamente por esta alerta.
- No se introduce una descarga por calendario. La descarga sigue siendo explícita y conservadora; estas guardas no cambian la progresión ni la recuperación.

### Corrección de prioridad de sentadilla — 09/11/2026

La evaluación real del catálogo curado de 97 candidatos (405 escenarios: cinco perfiles de equipamiento × 81 combinaciones de objetivo, experiencia, días y duración) detectó una selección poco adecuada en el perfil FullGym: `goblet-squat` aparecía en los 81 escenarios aunque también había sentadilla con barra y prensa/hack squat compatibles. La causa era una regla textual que asignaba prioridad 96 al goblet squat y solo 85 a la sentadilla con barra; el desempate por ID mantenía esa preferencia.

Se corrige la jerarquía sin excluir variantes:
- Sentadilla trasera/frontal con barra: prioridad superior cuando la experiencia y el material las permiten.
- Prensa y hack squat: prioridad alta por estabilidad y progresión de carga.
- Goblet squat: sigue siendo una opción válida y cargable, pero no debe desplazar sistemáticamente a los básicos más escalables en un gimnasio completo.
- Las variantes de peso corporal y bandas siguen disponibles cuando son las opciones compatibles o responden mejor al contexto.

La regresión verifica que sentadilla con barra y prensa superan al goblet squat en prioridad, y que el goblet squat conserva prioridad sobre una sentadilla sin carga. Esta corrección de ranking no sustituye la auditoría anatómica individual del catálogo PostgreSQL completo.

### Ajuste de series para fuerza — 09/11/2026

El techo por ejercicio se reduce de cuatro a tres series. El resumen oficial de ACSM 2026 indica 2–3 series por ejercicio para fuerza con cargas ≥80 % 1RM. El asignador puede dejar un déficit semanal visible si no hay capacidad compatible para repartir más trabajo; no debe compensarlo concentrando cuatro o cinco series en un solo ejercicio. El volumen total por grupo sigue siendo una decisión individualizada y no se deriva de un mínimo universal para cada músculo.

Referencia práctica ACSM 2026: [5 Things to Know About Creating an Effective Resistance Training Plan](https://www.acsm.org/effective-resistance-training-program-infographic/).


## Correcciones de evidencia y feedback — 10/11/2026

- La advertencia de frecuencia por grupo se limita al objetivo de fuerza. ACSM 2026 destaca al menos dos sesiones semanales de entrenamiento de fuerza, pero aplicar esa frecuencia a cada músculo es una heurística interna, no un mínimo universal. No se emite para hipertrofia ni para condición general.
- El adaptador de feedback muscular solo propone añadir una serie cuando todos los ejercicios prescritos para ese músculo en las dos últimas sesiones completas tienen respuesta explícita de estímulo bajo, recuperación y ausencia de molestias. Una respuesta adecuada, ausente, una molestia o una sesión incompleta impide tratar el músculo como insuficientemente estimulado.
- Para reducir una serie, el estímulo alto y la sensación de músculo todavía cargado deben aparecer juntos en el mismo ejercicio en al menos dos de las tres últimas sesiones, incluida la última; la reducción se aplica a ese mismo ejercicio.
- El mapeador crea exposiciones neutrales para ejercicios prescritos sin respuesta y conserva las sesiones parciales como no completadas. Si la prescripción estructurada más reciente no es utilizable, no recupera datos antiguos para simular evidencia reciente.
- Estos umbrales siguen siendo heurísticas operativas del producto, no reglas de ACSM. No se cambia el calendario de descarga ni se introduce una descarga automática fija.

Referencia principal: Currier et al., ACSM Position Stand 2026, DOI 10.1249/MSS.0000000000003897. La revisión encontró que la frecuencia de hipertrofia no cambia de forma consistente cuando el volumen semanal está igualado; para fuerza destaca cargas ≥80 % 1RM, 2–3 series por ejercicio y al menos dos sesiones semanales.


## Correcciones de auditoría — 11/11/2026

- El trabajo directo de abdominales es opt-in: la rutina predeterminada no exige crunches ni otros ejercicios directos de core. La ausencia de ese trabajo no debe generar advertencias de déficit; una prioridad explícita del profesional sí vuelve a activar el objetivo y su diagnóstico.
- El adaptador de feedback muscular utiliza el mismo techo de series por ejercicio que el generador: tres para fuerza y cinco para hipertrofia/condición general. Así una respuesta de poco estímulo no puede convertir un ejercicio de fuerza de tres series en uno de cuatro.
- El mapeador del adaptador de volumen recibe el historial de sesiones de fuerza más recientes primero. Una prescripción reciente no estructurada bloquea el uso de historial antiguo; una fila antigua no estructurada solo recorta el historial útil y no invalida tres exposiciones recientes válidas. Los controladores excluyen sesiones no destinadas a fuerza.
- Estas correcciones son reglas de coherencia del producto y de calidad de datos; no añaden umbrales fisiológicos ni cambian la estrategia reactiva de descarga.


### Coherencia durante una descarga reactiva — 11/11/2026

Cuando se aplica una descarga reactiva de siete días, la política bloquea durante esa ventana otros cambios automáticos de carga o volumen: reducciones generales, cambios de RIR, restauraciones y ajustes musculares de +1/-1 serie. Así un feedback aislado durante la propia descarga no puede contrarrestarla ni apilar otro cambio sobre las mismas sesiones futuras. Al terminar la ventana, la evaluación vuelve a depender del feedback nuevo y de sus cooldowns; esto no introduce una descarga por calendario. Es una guarda de coherencia del producto, no una regla fisiológica ni una pauta de ACSM.

## Coherencia del feedback muscular con el volumen efectivo — 13/11/2026

El asignador calcula la dosis semanal con `TrainingExerciseStimulus`: cuenta las series primarias y solo las contribuciones secundarias dinámicas revisadas por ID de ejercicio. El adaptador de feedback muscular debe usar la misma contabilidad.

Se detectó una discrepancia: el feedback y el volumen planificado futuro se agrupaban solo por `primaryMuscleGroups`, pero el techo semanal procedía de los objetivos de volumen efectivo. En un plan con remo/jalón y curl, por ejemplo, las series del tirón podían contar para bíceps en el generador pero no en el límite del adaptador; una respuesta de poco estímulo en el curl podía proponer una serie adicional aunque el volumen efectivo previsto ya alcanzase el techo.

La corrección:

- El mapeador de feedback obtiene los músculos efectivos mediante la misma tabla revisada de `TrainingExerciseStimulus`.
- El volumen de las sesiones futuras se calcula con esa misma función; no se infiere estímulo a partir del nombre del ejercicio.
- Solo cuentan las contribuciones secundarias aprobadas por ID (por ejemplo, bíceps en remos/jalones y tríceps en presses). Agarre, estabilización y co-contracción incidental siguen excluidos.
- La señal de feedback sigue siendo por ejercicio, no una medición independiente de cada músculo. Por tanto, se aplica a los músculos que el modelo considera efectivamente estimulados por ese ejercicio; es una heurística de producto que debe revisarse si cambia el formato de feedback.

Se añaden regresiones para comprobar que un remo contribuye a bíceps cuando está auditado, que los antebrazos no reciben crédito por el agarre y que las series secundarias previstas impiden un aumento redundante de volumen directo. No cambia ningún endpoint ni DTO; el contrato Android permanece igual.


## Matriz ampliada de splits — 14/11/2026

La evaluación de catálogo v8 cubre las **11 combinaciones de distribución y días que admite el generador**: automática (2–4 días), cuerpo completo (2–4), torso/pierna (2 y 4) y Push/Pull/Legs (3, 5 y 6). Se combinan con cinco perfiles de equipamiento, tres objetivos, tres niveles de experiencia y presupuestos de 35, 60 y 90 minutos: **1.485 escenarios de cuatro semanas**.

La matriz anterior de 405 escenarios solo ejercitaba la distribución automática de 2–4 días. Aunque había pruebas unitarias para PPL de 3, 5 y 6 días, no existía evaluación de calidad con el catálogo curado real para esos splits ni para las variantes explícitas FullBody/UpperLower. La ampliación cierra ese hueco de cobertura; no cambia la selección ni la prescripción del generador.

El artefacto identifica ahora el split de cada escenario y comprueba que cada semana contenga exactamente el número de sesiones solicitado, además de respetar el límite temporal por sesión. Los resultados siguen siendo una evaluación de software y metadatos curados, no una validación fisiológica individual ni una exportación de la PostgreSQL desplegada.


## Cobertura real del split FullBody — 14/11/2026

La matriz v8 detectó que las dos sesiones FullBody anteriores alternaban grupos completos: A concentraba empuje horizontal, remo y bisagra; B concentraba empuje/tracción vertical y trabajo unilateral. En escenarios de dos días esto dejaba algunos grupos principales con una sola exposición semanal, aunque el plan se llamase FullBody.

Se ha corregido la plantilla para que ambas sesiones incluyan sentadilla, bisagra, empuje horizontal, remo horizontal, empuje vertical y tracción vertical. El orden A/B alterna qué patrón aparece primero, mientras la selección conserva ejercicios estables durante el bloque y rota entre variantes compatibles cuando hay alternativas revisadas. El trabajo unilateral pasa a ser una variante opcional cuando el presupuesto y los déficits lo permiten; no desplaza los patrones básicos.

La matriz de catálogo exige los cinco patrones básicos en cada sesión FullBody de dos días y exige tracción vertical cuando existe un ejercicio compatible con material, objetivo, nivel y exclusiones. Si no existe, se conserva la tracción horizontal en lugar de inventar equipamiento o asignar una variante por encima del nivel del usuario. El límite temporal sigue siendo vinculante: no se añaden series para ocultar déficits y los accesorios se omiten antes de excederlo.

Esta decisión de producto busca que «FullBody» signifique cuerpo completo en cada sesión. No afirma que ACSM exija usar los seis patrones concretos; el Position Stand 2026 recomienda entrenar con esfuerzo alto al menos dos veces por semana e implicar los principales grupos musculares. La frecuencia por músculo y la dosis efectiva siguen siendo diagnósticos de planificación, no mínimos universales.


## Correcciones de la auditoría de splits v8 — 15/11/2026

La validación v8 detectó dos supuestos que debían expresarse mejor:

- La tracción vertical no es obligatoria si el catálogo no ofrece una variante compatible con el material, objetivo, experiencia y exclusiones. Por ejemplo, un principiante sin polea ni máquina asistida no debe recibir dominadas/chin-ups reservadas a nivel intermedio. En ese caso se mantiene el remo horizontal; la matriz comprueba esta excepción explícitamente.
- El PPL de cinco días pasa a un híbrido PPL + torso/pierna: Empuje, Tracción, Pierna, Tren superior y Tren inferior. Así el segundo estímulo inferior no queda comprimido en una única sesión de 30–40 series, y el volumen puede repartirse con el mismo presupuesto por sesión. PPL de tres y seis días conserva su estructura clásica.

La matriz de cinco perfiles no incluye un perfil estrictamente limitado a bandas y peso corporal: el perfil doméstico también dispone de barra, mancuernas y barra de dominadas. El catálogo curado contiene curl femoral con banda, pero aún no ofrece suficientes patrones compuestos con bandas para acreditar una rutina completa exclusivamente con ese material. No se deben excluir esas alternativas; hay que enriquecer y revisar el catálogo antes de afirmar que el modo bandas-only está cubierto.


## Sesiones FullBody de fuerza con 35 minutos — 16/11/2026

La matriz v8 encontró que repetir seis patrones cargados en cada sesión FullBody podía dejar algunas sesiones de fuerza en 36 minutos estimados cuando el límite solicitado era 35. No se debe resolver acortando artificialmente los descansos de los básicos ni redondeando hacia abajo la duración.

En el presupuesto mínimo de 35 minutos, las plantillas FullBody/Automática de fuerza conservan sentadilla, bisagra, empuje horizontal, remo horizontal y tracción vertical. Se omite el empuje vertical en esa sesión compacta: el empuje horizontal ya aporta trabajo a deltoides anteriores y tríceps, mientras se mantienen los básicos cargables prioritarios y la tracción vertical para dorsales. Con presupuestos superiores se conservan las seis direcciones/patrones. Es una decisión operativa del producto para respetar el tiempo, no una prescripción de ACSM ni una regla universal de selección.

Las regresiones verifican que las dos sesiones de fuerza de 35 minutos mantienen esos cinco patrones y respetan el límite. La matriz de catálogo aplica la misma excepción únicamente a fuerza con 35 minutos; no relaja los requisitos de los demás objetivos o presupuestos. Los aislamientos de cuádriceps de las pruebas unitarias no se duplican automáticamente: cuando ambos días ya contienen sentadilla y bisagra, una única exposición directa puede ser suficiente para el objetivo explícito y evita añadir trabajo redundante.

## Auditoría completa de splits y catálogo curado — 17/11/2026

Artefacto `training-generator-real-catalog-evaluation-v8`, generado por la ejecución de CI del SHA `0d46be7b897ed9f57236024d0329cad23155694a` (run [44057489285](https://github.com/jl-hita/DietoExpress/actions/runs/44057489285)). El artefacto se publicó aunque el job terminara fallando en cuatro aserciones de pruebas.

- Motor: `0.10.0`; 1.485 escenarios de cuatro semanas, 1.485 generaciones correctas, cero errores estructurales.
- Catálogo de evaluación: 97 candidatos curados; 63 IDs distintos seleccionados en el conjunto de escenarios. No equivale a la exportación completa de PostgreSQL.
- 9.299 advertencias acumuladas: 4.856 déficits frente a objetivos internos de dosis, 3.288 avisos de frecuencia en fuerza, 460 semanas sin estímulo directo de gemelos, 390 ajustes conservadores de objetivos por tiempo y 305 sesiones que superan el umbral interno de 30 series.
- Se evaluaron 20.520 sesiones: mediana de 13 series de trabajo, percentil 90 de 22 y máximo de 41. La duración mediana fue de 33 minutos, el percentil 90 de 52 y el máximo de 89. Ninguna superó el presupuesto solicitado; 1.885 quedaron exactamente en el límite.

### Volumen efectivo observado

Medianas por semana en los 495 escenarios de hipertrofia (todos los perfiles, splits, niveles y presupuestos), usando exclusivamente el mapa de contribuciones secundarias significativas de `TrainingExerciseStimulus`, no todas las etiquetas secundarias del catálogo:

| Grupo | Series efectivas medianas/semana |
|---|---:|
| Pecho | 10 |
| Dorsales | 11 |
| Espalda alta | 10 |
| Deltoides | 10 |
| Glúteos | 14 |
| Cuádriceps | 10 |
| Isquiotibiales | 8 |
| Bíceps | 12 |
| Tríceps | 14 |
| Gemelos | 4 |

Los déficits se concentraron en pecho (1.124 advertencias), espalda alta (1.036), deltoides (700), dorsales (584) e isquiotibiales (568). Son avisos repetidos por escenario y semana, no casos independientes. El déficit mediano de isquiotibiales y la distribución de 41 series en una sesión avanzada de dos días merecen revisión específica; no se deben resolver aumentando indiscriminadamente el número de ejercicios.

Los 3.288 avisos de frecuencia aparecen exclusivamente en fuerza: sobre todo Upper/Lower de dos días (1.620) y Push/Pull/Legs de tres días (1.588), donde cada grupo principal recibe una sola exposición semanal. ACSM 2026 resume la recomendación de entrenar todos los grandes grupos musculares al menos dos días por semana; por ello estos splits deben mostrarse como una elección menos alineada con el objetivo de fuerza, no como una frecuencia universalmente inadecuada para hipertrofia. Fuente oficial: [infografía ACSM del Position Stand 2026](https://www.acsm.org/wp-content/uploads/2026/03/Resistance-Training-Position-Stand-infographic.pdf).

### Equipamiento y catálogo

Los cinco perfiles evaluados no incluyen uno estrictamente limitado a bandas y peso corporal. El perfil doméstico también dispone de mancuernas, barra y otros elementos. En los 97 candidatos curados solo aparece una variante con banda; no se puede afirmar que el modo bandas-only esté validado. El dataset público RepDB sí contiene, por ejemplo, `banded-standing-row` (remo de pie con banda), pero no está incluido en esta selección curada y debe pasar revisión de metadatos antes de utilizarse: [registro público RepDB](https://exercise-dataset.com/exercises/banded-standing-row/). No se deben descartar las bandas; hay que ampliar la selección revisada y añadir un perfil de prueba realmente limitado a ese material.

### Regresiones de CI y seguridad

La ejecución del SHA `0d46be7b897ed9f57236024d0329cad23155694a` tuvo 1.181 pruebas .NET correctas y cuatro fallidas. Las cuatro fallidas eran supuestos de pruebas desactualizados: dos buscaban un texto de advertencia antiguo; una comparaba la duración máxima de dos planes completos con distinta composición en lugar de aislar el efecto del descanso; otra pedía un accesorio apto solo para hipertrofia en una solicitud de fuerza. Se han corregido esas regresiones en los commits posteriores de esta PR; la validación debe repetirse sobre el HEAD más reciente.

También se protegió `GET /api/exercise-catalog/images/audit`: antes era anónimo y devolvía el objeto completo de exportación, incluidos campos de revisión, contribuyente y `source_payload`, para ejercicios pendientes/rechazados y aportaciones profesionales. Ahora requiere el rol `superadmin`; la prueba y esta documentación reflejan esa restricción.

### Orden temporal del adaptador global

La consulta que alimenta la recomendación de contexto de sesión debe ordenar por `training_sessions.scheduled_date DESC, id DESC`, no por `training_session_records.updated_at`: editar hoy un registro antiguo no debe convertirlo en la exposición más reciente. El controlador se ha corregido y `TrainingExecutionContractTests` fija esta regresión.

### Pendientes

- Repetir CI y revisar el artefacto del HEAD más reciente; el artefacto v8 anterior no valida commits posteriores.
- Revisar la densidad de las sesiones avanzadas de dos días y el déficit de isquiotibiales sin imponer un techo fisiológico arbitrario ni una descarga periódica fija.
- Añadir y validar un perfil bandas-only después de ampliar la selección curada con ejercicios compatibles revisados.
- Completar la auditoría individual de la exportación PostgreSQL desplegada. La muestra aislada de 97 candidatos no la sustituye.



## Material de máquinas específico — 18/11/2026

El token genérico `machine` no es un material disponible válido y no funciona como comodín. Una máquina de press de pecho no acredita disponer de una máquina de curl femoral, ni a la inversa. Los ejercicios RepDB curados cuyo origen solo declara `machine` se asignan a un token específico por ID (por ejemplo, `chest-press-machine`, `lat-pulldown-machine` o `hip-abduction-machine`). Si no existe una asignación inequívoca, el registro vuelve a revisión manual y no entra en el generador.

La migración `exercise-catalog-repdb-specific-machine-equipment-v1` actualiza únicamente aprobaciones automáticas RepDB, preserva revisiones humanas y aportaciones profesionales, y elimina la compatibilidad bidireccional del comodín. Los perfiles de evaluación enumeran máquinas concretas; no incluyen `machine`.

La matriz doméstica existente **no es bandas-only**: también ofrece barra, mancuernas y barra de dominadas. El catálogo curado conserva `banded-standing-curl` como aislamiento útil, pero no contiene todavía suficientes patrones compuestos con banda para generar una rutina completa de cuerpo entero solo con bandas y peso corporal. Una prueba específica exige que esa solicitud falle explicando la falta de ejercicios compatibles, en vez de completar el plan con máquinas o material inventado. La cobertura bandas-only queda pendiente de incorporar y revisar ejercicios compuestos adecuados; no se excluyen las variantes de banda disponibles.

Si RepDB marca un ejercicio como peso corporal pero el campo de equipamiento declara una barra de dominadas, banda u otro soporte, prevalece el requisito explícito. Si declara una máquina genérica sin ID curado, la bandera de peso corporal no puede convertirla en un ejercicio sin material: queda pendiente de revisión manual.


### Tokens específicos de máquina en pruebas y evaluaciones

Los perfiles de prueba deben declarar el aparato concreto, igual que los registros curados del catálogo. Referencias utilizadas por la matriz sintética:

| Ejercicio | Token requerido |
|---|---|
| Prensa de piernas | `leg-press-machine` |
| Curl femoral | `leg-curl-machine` |
| Extensión de cuádriceps | `leg-extension-machine` |
| Elevación de gemelos | `calf-raise-machine` |
| Abducción de cadera | `hip-abduction-machine` |
| Press de hombros | `shoulder-press-machine` |

El token genérico `machine` se mantiene únicamente en pruebas negativas: no acredita disponibilidad de ninguna máquina específica y tampoco debe aceptarse como requisito de un ejercicio curado. Así se evita que una máquina distinta habilite un ejercicio que el usuario no puede realizar.


## Evidencia de feedback por ejercicio completo y dolor — 21/11/2026

La ruta de feedback muscular automática debe distinguir una sesión marcada como completada de un ejercicio cuyas series de trabajo realmente se completaron. Un registro de sesión puede estar completo aunque un ejercicio concreto haya omitido series por tiempo, material, fatiga u otro motivo.

- El mapeador solo considera evidencia de volumen completada cuando el feedback del ejercicio confirma que las series planificadas coinciden con la prescripción y todas las series de trabajo están marcadas como completadas. Un feedback ausente sigue siendo neutral; un feedback presente sin recuentos verificables o con series omitidas no puede justificar añadir ni retirar series por esta ruta.
- `skippedSetReason = pain` se conserva como señal de seguridad independiente del campo de molestias. Bloquea los ajustes ordinarios de volumen y produce una propuesta de pausa/revisión.
- Las omisiones por tiempo, equipamiento, enfermedad, motivación u otros motivos no se reinterpretan como evidencia de dosis insuficiente o excesiva. La adaptación específica por ejercicio mantiene su propia lógica para señales repetidas de fatiga.
- No cambia ningún endpoint ni DTO. Android ya envía `plannedSets`, `completedSets`, `skippedSetReason` y el detalle de las series de trabajo; el backend endurece únicamente la interpretación de ese feedback.


## Adaptaciones automáticas sin cambios efectivos — 21/11/2026

Una propuesta no se considera aplicada por el mero hecho de que la política permita intentarlo. Si no existe ninguna sesión futura estructurada y elegible, o el ajuste no puede modificar realmente una prescripción, `TrainingAutoAdaptationApplier` revierte la transacción y deja la propuesta pendiente (`TryApplyAsync = -1`). No debe marcarse `approved` ni guardar `applied_future_sessions = 0` como si el sistema hubiera aplicado el cambio.

La regresión protege el orden: primero se verifica que al menos una sesión futura cambió; solo después se actualiza el estado de la propuesta. Esto conserva la trazabilidad y permite que un profesional resuelva los casos sin sesiones elegibles. No modifica umbrales de adaptación, cooldowns, descargas ni contratos API/Android.


## Aplicación automática idempotente bajo concurrencia — 22/11/2026

La propuesta de adaptación se bloquea con `SELECT ... FOR UPDATE` antes de evaluar la política o modificar sesiones futuras. Esto serializa los reintentos que pueden encontrar la misma propuesta pendiente después de un `INSERT ... ON CONFLICT DO NOTHING`: la segunda ejecución espera y, cuando obtiene el bloqueo, comprueba que la propuesta siga pendiente y que coincidan el plan y la acción.

Después de modificar sesiones, la actualización de la propuesta debe afectar exactamente una fila. Si el estado cambió durante la operación o la propuesta ya no corresponde al plan/acción, se lanza un error y se revierte la transacción completa; no quedan sesiones modificadas con una propuesta sin confirmar.

Esta protección es de idempotencia y consistencia transaccional. No cambia los criterios de fatiga/progresión, los cooldowns, la política de descarga ni ningún endpoint, DTO o contrato Android.

## Prioridad profesional frente a desempates predeterminados

Cuando el profesional establece una prioridad o un objetivo semanal explícito para un grupo muscular, los accesorios cuya musculatura principal coincide con ese objetivo se ordenan antes que las heurísticas predeterminadas de selección (por ejemplo, reservar primero un curl femoral o una extensión de cuádriceps). La prioridad no elimina los filtros de material, experiencia, exclusiones ni el cálculo de duración: si ningún candidato compatible cabe en el presupuesto, el generador conserva el límite y comunica el déficit en el informe de calidad.

La prioridad se aplica a la musculatura principal declarada del accesorio; no convierte el trabajo secundario en series primarias ni altera el crédito de estímulo definido por `TrainingExerciseStimulus`.
 
## Diagnóstico de dosis sobre la prescripción final — 30/11/2026

Los avisos de objetivos semanales deben calcularse después de aplicar la rampa de volumen y cualquier descarga planificada. Antes se reutilizaban los avisos del asignador, calculados sobre las series previas a la rampa; por ejemplo, una prioridad explícita de gemelos podía mostrar 10 series en la advertencia aunque la prescripción final tuviera 8 en las semanas introductorias. Ahora el generador recalcula cobertura y dosis efectiva a partir de las sesiones finales. Las semanas introductorias identifican que la reducción es deliberada; una descarga planificada no se etiqueta como déficit ordinario. La matriz de prioridad comprueba que cada aviso coincide con las series efectivas finales y que el presupuesto sigue respetándose.

### Regresión del informe final de dosis — 30/11/2026

`QualityReportCalculatesEffectiveVolumeAndFrequencyByWeek` comprueba semana por semana la dosis efectiva que queda después de la rampa: si está por debajo del mínimo orientativo, debe existir exactamente un aviso con el número final de series; si alcanza el mínimo, no debe aparecer. En las semanas introductorias el aviso identifica expresamente la rampa. Así se evita volver a comparar el informe final con cifras provisionales del asignador calculadas antes de modificar las series.


### Asignación de series con prioridad profesional explícita — 01/12/2026

La prioridad profesional no debe limitarse a decidir qué accesorio entra en la sesión: también debe influir en qué ejercicio recibe las series adicionales cuando el tiempo disponible obliga a elegir. El asignador da precedencia a ejercicios que, según la auditoría explícita de estímulo, entrenan efectivamente el grupo priorizado. Esto puede favorecer un aislamiento útil (por ejemplo, elevación de gemelos) cuando ningún básico proporciona ese estímulo; si un básico sí entrena de forma relevante el músculo priorizado, conserva esa opción. Los ejercicios no priorizados mantienen el orden habitual: básicos antes que accesorios.

La prioridad no añade tiempo ni volumen por la fuerza: siguen vigentes el presupuesto de sesión, el máximo de series por ejercicio, los techos musculares y las restricciones de material, experiencia y exclusiones. Si el objetivo no cabe, el informe mantiene la advertencia con la dosis realmente alcanzada. La prueba `ExplicitPriorityAccessoryReceivesAvailableVolumeBeforeNonPriorityCompound` deja un único set adicional disponible y comprueba que se asigna al accesorio de gemelos priorizado, sin quitar la dosis base del press banca.
