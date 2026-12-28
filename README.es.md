<h1 align="center">Add-Ins de TIA Portal V20, V21 y V21.1 y aplicaciones satélite</h1>

<p align="center"> <img src="assets/Brand/favicon.svg" alt="PLC-Framework" width="140" height="140"> </p>

<p align="center"><b><a href="https://plc-framework.github.io/TIA-Portal-Add-Ins/?lang=es">Documentación</a></b> · <a href="README.md">English</a> · Español</p>

Un <b>Add-In de TIA Portal</b> que reúne la estructura de carpetas y las reglas de nombres de un proyecto en un único fichero de configuración versionado, junto con las <b>aplicaciones de escritorio que lanza</b> desde el menú de TIA. Escrito sobre Siemens Openness para <b>TIA Portal V17–V20, V21 y V21.1</b>.

## Qué hace

Haz clic con el botón derecho en el proyecto, en un PLC, en una carpeta o en una selección de bloques, y:

|  |  |
| --- | --- |
| **Config. Editor** | edita `.plc-framework\config.json` (la jerarquía de carpetas y las reglas de nombres) y lo valida mientras escribes |
| **Create project hierarchy** | crea ese árbol de carpetas dentro del PLC, unidades de software incluidas |
| **Data block snapshot** | lee los bloques de datos seleccionados por el servidor web de la propia CPU y escribe un `.xlsx` por bloque |
| **Open project folder** | abre la carpeta del proyecto, donde están `.plc-framework\` y sus exportaciones e informes |
| **Core updater** | compara el programa con la biblioteca core en la que se basa; después descarga lo que falta o está desactualizado y devuelve los bloques del core a sus carpetas, solo lo que pidas |
| **Export objects** | escribe la selección en `.plc-framework\exports\` en todos los formatos que TIA ofrece para cada objeto |
| **Import objects** | trae ficheros de una carpeta de Windows a una carpeta del proyecto y pregunta una vez antes de sobrescribir nada |

La configuración vive **dentro del proyecto de TIA**, en `.plc-framework\`, así que viaja con el proyecto.

## Inicio rápido

1. **Requisitos**: TIA Portal V17–V20, V21 o V21.1, .NET Framework 4.8, permisos de administrador una vez y tu usuario de Windows en el grupo local **"Siemens TIA Openness"**. Sin él, el Add-In no aparece y TIA no dice por qué.
2. Descarga el archivo de la versión, descomprímelo donde quieras y ejecuta `install.cmd` como administrador.
3. En TIA Portal, actívalo en *Opciones → Add-Ins* (*Options → Add-Ins*): el paquete **no está firmado**, así que TIA lo lista como no fiable hasta que lo hagas. Es lo esperado, no un fallo.
4. Reinicia TIA Portal (no detecta un paquete copiado mientras está abierto) y haz clic con el botón derecho en el proyecto o en un PLC del árbol del proyecto.

Cómo desinstalarlo y qué hacer cuando el Add-In no aparece: [Primeros pasos](docs/index.html?lang=es#getting-started).

## Qué esperar

Está en una **fase temprana**. Se usa a diario en los proyectos de un ingeniero y se ha probado con dos CPU reales y con TIA Portal V20, V21 y V21.1, pero eres de las primeras personas fuera de eso. La jerarquía y las reglas de nombres salen de **tu** `config.json`: sin él obtienes el editor y una plantilla para empezar, no un resultado, así que pruébalo primero en un proyecto de pruebas. Todavía no hay migración entre versiones del formato de configuración. Se publica precisamente para recibir opiniones: abre una incidencia con lo que hiciste, lo que pasó y la versión que muestra la ventana *About*.

## Compilación

**No se puede compilar desde un clon limpio**, y no es un descuido: compila contra los ensamblados de Siemens Openness, que tienen licencia y no se pueden redistribuir, así que viven fuera del repositorio. La forma admitida de usarlo son los binarios publicados. Todo lo demás (el modelo de configuración y sus validadores, el cliente del servidor web, las ventanas) se compila y se prueba sin TIA Portal. Consulta [Desarrollo](docs/index.html?lang=es#development).

## Documentación

Una sola página, en inglés y en español, en **[plc-framework.github.io/TIA-Portal-Add-Ins](https://plc-framework.github.io/TIA-Portal-Add-Ins/?lang=es)**: la misma que [docs/index.html](docs/index.html) en este repositorio.

1. [Primeros pasos](docs/index.html?lang=es#getting-started): requisitos, instalación, desinstalación y problemas
2. [Configurar un proyecto](docs/index.html?lang=es#configuration): el contrato de `config.json`, sus validadores, el JSON Schema y cómo se mantienen fuera los secretos
3. [Un token de GitHub para leer un core](docs/index.html?lang=es#github-token): un token que puede leer un repositorio y nada más, y dónde se pone
4. [Las aplicaciones satélite](docs/index.html?lang=es#satellites): qué hace cada ventana y las decisiones que hay detrás
5. [Arquitectura](docs/index.html?lang=es#architecture): las capas, la convención de nombres y dónde se instala cada cosa
6. [Notas sobre Openness](docs/index.html?lang=es#openness-notes): la API de Add-Ins tal como la declaran los ensamblados, las diferencias entre V20 y V21, el Publisher y la confianza parcial
7. [Desarrollo](docs/index.html?lang=es#development): compilación, pruebas y cómo se publican las versiones
8. [Referencia](docs/index.html?lang=es#reference): la [API del servidor web de S7-1x00](docs/index.html?lang=es#s7-1x00-webserver-api) medida contra dos CPU reales, los [ficheros de exportación de S7](docs/index.html?lang=es#s7-exports), los [manifiestos de plantilla](docs/index.html?lang=es#template-manifest) y el modelo de objetos de Openness de [V20](docs/index.html?lang=es#tia-portal-v20-openness-object-model) y de [V21](docs/index.html?lang=es#tia-portal-v21-openness-object-model)

## Cómo se hizo

Escrito con ayuda de **[Claude Code](https://claude.com/claude-code)**. Cada decisión de diseño, y cada afirmación de "verificado" en la documentación, es del mantenedor: lo de Openness se leyó de los propios ensamblados, las medidas del servidor web se tomaron contra dos CPU reales y la versión publicada se instaló en dos máquinas reales.

## Licencia

MIT: consulta [LICENSE](LICENSE). Los binarios publicados incluyen componentes de terceros con sus propias condiciones; consulta [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

**No está afiliado a Siemens ni cuenta con su respaldo.** TIA Portal y Openness son productos de Siemens, con licencia aparte, y sin ellos nada de esto funciona. Aquí no se redistribuye ningún binario de Siemens.
