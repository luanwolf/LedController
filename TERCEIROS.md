# Código e dados de terceiros

| O que | De onde veio | Licença | Onde está aqui |
| --- | --- | --- | --- |
| Protocolo das memórias (chip ENE, "Aura") | [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB), `ENESMBusController`, de Adam Honse (CalcProgrammer1) e colaboradores | GPL-2.0-or-later | `src/Leds.cs`, classe `Ene`. Reescrito em C# em dezembro de 2026 |
| Lista de modelos com LED | Códigos e nomes extraídos do OpenRGB | GPL-2.0-or-later | `devices.txt` |
| Módulo `SmbusPIIX4.bin` | [PawnIO.Modules 0.2.12](https://github.com/namazso/PawnIO.Modules/tree/0.2.12), de Steve-Tech e colaboradores. Código-fonte em `SmbusPIIX4.p` | LGPL-2.1-or-later | `SmbusPIIX4.bin`, sem alteração. Texto da licença em `LICENSES/` |

O driver [PawnIO](https://pawnio.eu/) não vem neste repositório. Quem for usar instala por conta própria.

O controle do teclado Philco PKB92 não tem relação com o OpenRGB. Para descobrir os comandos, foi analisado o programa do
fabricante, e nenhum arquivo ou código dele está aqui.

As marcas citadas pertencem aos seus donos. O LED Controller não tem vínculo com o OpenRGB, o PawnIO, a Philco, a GeIL, a
ASUS nem com outro fabricante.
