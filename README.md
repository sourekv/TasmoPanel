# TasmoPanel

Aplikace pro Windows (WPF, .NET 8) k lokálnímu ovládání zařízení **Tasmota** a **Shelly**: bez cloudu, bez MQTT, bez registrace.

## Funkce
- Vyhledání zařízení v síti (automaticky v lokálních /24 sítích, nebo vlastní rozsah: `192.168.1.0/24`, `192.168.2.10-60`, jednotlivé IP)
- Ruční přidání podle IP s automatickým rozpoznáním typu
- Zapínání a vypínání (i vícekanálová relé), stmívání, barvy RGB světel
- Senzory (teplota, vlhkost, tlak…) a měření spotřeby (W, V, A, kWh)
- Místnosti s hromadným „Vše zapnout / Vše vypnout“
- Vlastní pojmenování zařízení, volitelné heslo webového rozhraní
- Stav se obnovuje každých 5 s

Podporováno: Tasmota (HTTP `/cm`), Shelly Gen1 (`/status`, `/relay`, `/light`), Shelly Gen2+ (RPC `/rpc/...`).

Seznam zařízení se ukládá do `%APPDATA%\TasmoPanel\devices.json`.

## Sestavení

Vyžaduje .NET 8 SDK.

```
dotnet publish src/TasmoPanel/TasmoPanel.csproj -c Release -o publish
```

Výsledkem je jediný samostatný soubor `publish/TasmoPanel.exe` (bez instalátoru, na cílovém PC není potřeba .NET runtime). Stačí ho zkopírovat kamkoli, spustit a připnout na hlavní panel.

Pro vývoj: `dotnet run --project src/TasmoPanel`

Ikonu generuje `tools/make-icon.ps1` (PowerShell 7).

## Testovací nástroj

`tools/TasmoCli` sdílí kód s aplikací a umožňuje vyzkoušet hledání a ovládání bez okna:

```
dotnet run --project tools/TasmoCli -- scan 192.168.2.0/24
dotnet run --project tools/TasmoCli -- state 192.168.2.192
dotnet run --project tools/TasmoCli -- power 192.168.2.192 on
```