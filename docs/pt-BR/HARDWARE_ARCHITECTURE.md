# Arquitetura da Camada de Serviços de Hardware (`HardwareServices`)

Este documento descreve a estrutura de arquivos, divisão de responsabilidades e colaboração entre os componentes localizados em `src/System/HardwareServices`.

## 1. Visão Geral

`HardwareServices` é o núcleo de monitoramento de hardware do LiteMonitor. Ele faz a interface com drivers de baixo nível (`LibreHardwareMonitor` / APIs do Windows), coleta dados de CPU, GPU, memória, rede, disco, bateria e FPS, e os padroniza em pares chave-valor (`Key-Value`) consumidos pela camada de interface.

## 2. Diagrama de Arquitetura

```mermaid
graph TD
    HM[HardwareMonitor - Controlador Principal] --> HVP[HardwareValueProvider - Distribuidor]

    HVP --> SM[SensorMap - Sensores Gerais]
    HVP --> NM[NetworkManager - Rede]
    HVP --> DM[DiskManager - Disco]
    HVP --> FPS[FpsCounter - Taxa de Quadros]
    HVP --> BAT[BatteryService - Bateria]

    SM --> HR[HardwareRules - Regras de Prioridade]
    SM --> Matcher[SensorMatcher - Correspondência de Nomes]
    SM --> CP[ComponentProcessor - Agregações]

    NM --> PCM[PerformanceCounterManager - Contadores do Windows]
    DM --> PCM
```

## 3. Responsabilidades por Arquivo

### 3.1 Gerenciamento Central e Distribuição

| Arquivo | Responsabilidade |
|---|---|
| **HardwareMonitor.cs** | *(No diretório pai `src/System/`)* Ponto de entrada e orquestrador do monitoramento. Inicializa o objeto `Computer`, gerencia o ciclo `UpdateAll` e coordena inicialização, pausa, recarga e liberação dos serviços. |
| **HardwareValueProvider.cs** | **Central de Dados**. Expõe `GetValue(key)` para a UI. Roteia solicitações conforme o prefixo da chave (`NET.`, `DISK.`, `CPU.`, `BAT.`, `FPS`, etc.) para o gerente correspondente e mantém o cache de leituras. |

### 3.2 Mapeamento e Identificação de Sensores

| Arquivo | Responsabilidade |
|---|---|
| **SensorMap.cs** | **Núcleo de Mapeamento**. Constrói e mantém a tabela `FastMap` (`Key -> ISensor`), percorrendo os dispositivos e delegando a identificação ao `SensorMatcher`. |
| **HardwareRules.cs** | **Regras de Negócio**. Define prioridades entre dispositivos (ex.: GPU dedicada > GPU integrada) e distinção entre VRAM dedicada e compartilhada. |
| **SensorMatcher.cs** | **Tradutor de Nomes**. Mapeia nomes brutos variados de sensores (ex.: `"CPU Package"`, `"Tctl/Tdie"`) para chaves padronizadas (`CPU.Temp`, etc.). |
| **FanMapper.cs** | **Mapeamento de Ventoinhas**. Trata o mapeamento dedicado de ventoinhas e bombas de water cooler (CPU Fan, CPU Pump, Case Fan). |
| **ComponentProcessor.cs** | **Agregação de Dados**. Calcula valores derivados quando não há sensor único direto (ex.: média de carga de núcleos ou maior temperatura entre núcleos). |

### 3.3 Gerenciadores Especializados de Hardware

| Arquivo | Responsabilidade |
|---|---|
| **NetworkManager.cs** | **Rede**. Monitora velocidades de upload e download, gerencia contadores de tráfego diário/sessão, seleção de placa de rede e filtragem opcional de tráfego SMB. |
| **DiskManager.cs** | **Disco**. Monitora velocidade de leitura/escrita e temperatura de armazenamento, com suporte à seleção automática ou manual do disco. |
| **BatteryService.cs** | **Bateria**. Trata carga, potência, tensão e corrente da bateria, ajustando o sinal conforme carga/descarga. |
| **FpsCounter.cs** | **Taxa de Quadros (FPS)**. Gerencia a sessão ETW via `LiteMonitorFPS.exe` e limpeza de processos residuais ao encerrar. |

### 3.4 Infraestrutura e Utilitários

| Arquivo | Responsabilidade |
|---|---|
| **PerformanceCounterManager.cs** | **Contadores do Sistema**. Encapsula a API `PerformanceCounter` do Windows para leitura leve e estável de CPU, frequência, memória, rede e disco quando habilitado. |
| **DriverInstaller.cs** | **Instalador de Drivers/Componentes**. Gerencia verificação, download e instalação assistida do driver `PawnIO` e do componente auxiliar `LiteMonitorFPS.exe`. |
| **HardwareScanner.cs** | **Scanner para UI**. Lista discos, adaptadores de rede, GPUs, ventoinhas e sensores de placa-mãe para os menus suspensos de configuração. |
| **SystemOptimizer.cs** | **Otimização de Memória**. Invoca APIs de sistema como `EmptyWorkingSet` para o recurso de limpeza de memória. |

## 4. Princípios de Design

1. **Desacoplamento**: `SensorMap` delega regras de prioridade ao `HardwareRules` e correspondência textual ao `SensorMatcher`.
2. **Prioridade Consistente**: `HardwareRules` evita que sensores secundários sobrescrevam métricas principais (ex.: iGPU sobre dGPU).
3. **Desempenho**: `HardwareValueProvider` armazena resultados em cache por ciclo de atualização, e `NetworkManager`/`DiskManager` priorizam contadores do Windows quando configurado.
