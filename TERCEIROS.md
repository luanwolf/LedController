# Código e dados de terceiros

| O que | De onde veio | Licença | Onde está aqui |
| --- | --- | --- | --- |
| Protocolo das memórias (chip ENE, "Aura") | [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB), `ENESMBusController`, de Adam Honse (CalcProgrammer1) e colaboradores | GPL-2.0-or-later | `src/Leds.cs`, classe `Ene`. Reescrito em C# em dezembro de 2026 |
| Lista de modelos com LED | Códigos e nomes extraídos do OpenRGB | GPL-2.0-or-later | `devices.txt` |
| Módulo `SmbusPIIX4.bin` | [PawnIO.Modules 0.2.12](https://github.com/namazso/PawnIO.Modules/tree/0.2.12), de Steve-Tech e colaboradores. Código-fonte em `SmbusPIIX4.p` | LGPL-2.1-or-later | `SmbusPIIX4.bin`, sem alteração. Texto da licença em `LICENSES/` |

O driver [PawnIO](https://pawnio.eu/) é instalado à parte e não vem neste repositório.

O protocolo do teclado Philco PKB92 não veio do OpenRGB. Ele foi entendido pela análise do programa do fabricante, só
para o app conseguir conversar com o teclado. Nenhum arquivo ou código desse programa está aqui.

As marcas citadas são dos seus donos. Este projeto não tem vínculo com OpenRGB, PawnIO, Philco, GeIL, ASUS ou qualquer
outro fabricante.
