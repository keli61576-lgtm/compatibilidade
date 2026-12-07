# DualShock Compat

Aplicativo Windows (`.exe`) que transforma qualquer **controle generico Bluetooth ou USB** (Ipega, Terios, Mocute, PS2/PS3 generico, Switch generico etc.) em um **PlayStation DualShock 4 oficial** (ou **Xbox 360 / XInput**) no Windows via **ViGEmBus**.

## Recursos
- **Compatibilidade total na Steam:** emulacao nativa como **Sony DualShock 4** (botões △ ○ ✕ □, D-Pad, analógicos, L2/R2, Share, Options, PS e L3/R3).
- **Jogos fora da Steam (Epic, GOG, emuladores, piratas):** troca instantanea para **Xbox 360 (XInput)** com um clique.
- **Presets prontos + Assistente Passo a Passo:** corrige botões trocados ou eixos invertidos clicando apenas em *"Mapear Controle Passo a Passo"*.
- **Auto-salvamento por controle:** cada controle Bluetooth/USB salva seu proprio mapeamento em `%LOCALAPPDATA%\DualShockCompat\profiles.json`.
- **Zona morta ajustável** e inversão independente dos eixos Y.

## Pre-requisitos no Windows
1. Instale o driver **[ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/latest)** (unico driver necessario).
2. *(Opcional, se algum jogo detectar 2 controles ao mesmo tempo)* Instale o **[HidHide](https://github.com/nefarius/HidHide/releases/latest)** e oculte o controle generico fisico marcando o `DualShockCompat.exe` na aba Applications.

## Como usar
1. Conecte seu controle generico via **Bluetooth** ou **USB** no Windows.
2. Abra o `DualShockCompat.exe`.
3. Selecione o controle na lista superior.
4. Escolha um **Preset** ou clique em **Mapear Controle Passo a Passo** para calibrar cada botao na posição exata do PlayStation.
5. Para jogar na **Steam**, mantenha em **PlayStation DualShock 4**. Para jogos **fora da Steam** que só aceitam XInput, selecione **Xbox 360 / XInput**.
