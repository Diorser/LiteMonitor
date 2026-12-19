[中文文档](./README.md) | [English](./README.en.md)

# <img src="./resources/screenshots/logo.png" width="28" style="vertical-align: middle; margin-top: -4px;" /> LiteMonitor

Um monitor de hardware leve e altamente personalizável para desktop Windows — acompanhe CPU, GPU, memória, bateria, disco, rede e muito mais em tempo real.

Oferece exibição em modo painel vertical, barra horizontal, barra de tarefas e painel web, além de troca de temas, suporte multilíngue (incluindo Português do Brasil `pt-BR` e Inglês `en-US`), transparência e alertas visuais em três níveis — tudo em uma interface limpa e configurável.

> 🟢 **Baixe a versão mais recente:** [📦 GitHub Releases → LiteMonitor mais recente](https://github.com/Diorser/LiteMonitor/releases/latest)  /  [⏬ Site Oficial (Espelho CN)](https://litemonitor.cn/)

> 🟢 **Recursos de Limpeza de Memória e Plugins Personalizados:** confira o [Guia de Desenvolvimento de Plugins (sem programação)](./docs/pt-BR/PLUGIN_DEV_GUIDE.md)

![Interface Principal do LiteMonitor](./resources/screenshots/overview.png)

### 🟢 Modo Barra Horizontal / Barra de Tarefas
![LiteMonitor em Modo Barra Horizontal e Barra de Tarefas](./resources/screenshots/overview3.png)

---

# 🖥️ Recursos de Monitoramento

| Categoria | Métricas Monitoradas |
|------|-----------|
| 💻 **Processador (CPU)** | Uso total, temperatura, frequência (clock), consumo de energia, tensão, ventoinha e bomba de water cooler em tempo real. |
| 🎮 **Placa de Vídeo (GPU)** | Uso da GPU, temperatura do núcleo, uso de VRAM, frequência, consumo e ventoinha; compatível com NVIDIA, AMD e Intel. |
| 🖥️ **Sistema (HOST)** | Uso de memória RAM, taxa de quadros (FPS em tempo real), temperatura de disco, temperatura da placa-mãe e ventoinha do gabinete. |
| 🔋 **Bateria (Battery)** | Nível de carga, consumo/potência, corrente e tensão em notebooks e dispositivos portáteis. |
| 💽 **Disco (Disk)** | Velocidade de leitura e gravação (KB/s, MB/s) para análise de I/O, com seleção automática ou manual da unidade. |
| 🌐 **Rede (Network)** | Velocidade de upload e download em tempo real com escolha automática ou manual do adaptador de rede. |
| 📈 **Histórico de Tráfego (Traffic)** | Estatísticas diárias, semanais, mensais, trimestrais e anuais de upload e download, com filtro opcional de tráfego local SMB. |
| 🔌 **Sistema de Plugins (Plugin)** | Monitore cotações cripto, câmbio, repositórios GitHub, latência de proxy/rede, APIs JSON personalizadas e serviços integrados. *(Nota: os plugins integrados `Crypto`, `Exchange`, `GitHub`, `ProxyLatency` e `UniversalAPI` usam APIs globais; `Bilibili`, `Hitokoto`, `Holiday`, `PublicIP`, `Stock`, `Weather` e `WeiboHot` consultam APIs upstream chinesas.)* |
| 🔧 **Sensores de Hardware (Sensors)** | Visualizador detalhado em árvore com todos os sensores do sistema, busca por nome e cópia rápida de IDs e valores. |

> 💡 O LiteMonitor está em evolução contínua. Sugestões de novas métricas ou melhorias são bem-vindas em [GitHub Issues](https://github.com/Diorser/LiteMonitor/issues)!

---

### 🟢 Teste de Velocidade de Rede
![Teste de Velocidade de Rede do LiteMonitor](./resources/screenshots/overview4.png)  👉 ![Menu do LiteMonitor](./resources/screenshots/overview5.jpg)

### 🟢 Histórico de Monitoramento
![Histórico de Monitoramento do LiteMonitor](./resources/screenshots/overview9.png)

### 🟢 Histórico de Tráfego
![Histórico de Tráfego do LiteMonitor](./resources/screenshots/overview7.png)

### 🟢 Monitoramento Web
![Painel Web do LiteMonitor](./resources/screenshots/web.png)

---

# ✨ Funcionalidades do Produto

| Recurso | Descrição |
|---|---|
| 🎨 **Temas Personalizáveis** | Defina cores, fontes, espaçamentos e bordas arredondadas via JSON ou pelo Editor de Temas integrado (Sistema de Temas v2). |
| 🟥🟨🟩 **Alertas em Três Cores** | Barras e valores mudam de cor automaticamente conforme os limites configurados, com limiares independentes para rede e disco. |
| 🌍 **Interface Multilíngue** | Suporte integrado a múltiplos idiomas (`pt-BR`, `en-US`, `zh`, `zh-tw`, `ja`, `ko`, `fr`, `de`, `es`, `ru`) com troca instantânea sem reiniciar. |
| 📊 **Gerenciamento de Itens** | Exiba, oculte, renomeie, personalize unidades (`{u}`) e reordene métricas de forma independente no Painel Principal e na Barra de Tarefas. |
| 🧮 **Modo Barra Horizontal** | Layout compacto em duas linhas com largura dinâmica por coluna, formatação inteligente de unidades e cálculo automático de largura. |
| 📏 **Largura Ajustável** | Altere a largura do painel pelo menu ou configurações com reorganização imediata. |
| 🔠 **Escala de Interface (UIScale)** | Adaptação automática de DPI combinada com fator de escala personalizado para telas HD, Full HD e 4K. |
| 🎞️ **Animações Suaves** | Transição suavizada de valores numéricos com velocidade configurável. |
| 🪟 **Recursos de Janela** | Cantos arredondados, opacidade ajustável, modo Sempre no Topo e renderização nítida de texto. |
| 🧭 **Ocultar na Borda** | Recolhe automaticamente ao encostar nas bordas da tela e reaparece ao passar o mouse (compatível com múltiplos monitores). |
| 🧲 **Limitar à Tela** | Impede que a janela seja arrastada para fora da área visível do monitor. |
| 👆 **Clique Transparente** | Permite que cliques do mouse atravessem a janela para interagir com aplicativos abaixo dela. |
| 🔍 **Formatação Inteligente** | Conversão automática de unidades, casas decimais adaptativas e remoção inteligente de `/s` em modos compactos. |
| 🔄 **Verificação de Atualizações** | Verificação silenciosa na inicialização e janela interativa sob demanda, com suporte a GitHub e espelhos alternativos. |
| 🚀 **Iniciar com o Windows** | Configura inicialização automática com privilégios adequados via Agendador de Tarefas do Windows. |
| 📂 **Configuração Portátil** | Todas as preferências são salvas em `settings.json` na pasta do programa, facilitando backup e migração. |

---

## 📦 Instalação e Uso

1. Acesse a página de [Releases no GitHub](https://github.com/Diorser/LiteMonitor/releases) e baixe o pacote `.zip` mais recente.
2. Extraia os arquivos em uma pasta local e execute `LiteMonitor.exe`.
3. O aplicativo detecta automaticamente o idioma do sistema (por exemplo, Português do Brasil `pt-BR` ou Inglês `en-US`) e carrega o arquivo de idioma correspondente em `resources/lang/`.

---

## 🌐 Suporte Multilíngue

Os arquivos de tradução ficam em `/resources/lang/`:

| Idioma | Arquivo |
|---|---|
| Português (Brasil) | `pt-br.json` |
| Inglês (EUA) | `en.json` |
| Chinês Simplificado | `zh.json` |
| Chinês Tradicional | `zh-tw.json` |
| Japonês | `ja.json` |
| Coreano | `ko.json` |
| Francês | `fr.json` |
| Alemão | `de.json` |
| Espanhol | `es.json` |
| Russo | `ru.json` |

---

## 🎨 Sistema de Temas

Os temas ficam armazenados em `/resources/themes/` no formato JSON.

Exemplo:
```json
{
  "name": "DarkFlat_Classic",
  "layout": { "rowHeight": 40, "cornerRadius": 10 },
  "color": {
    "background": "#202225",
    "textPrimary": "#EAEAEA",
    "barLow": "#00C853"
  }
}
```

> ✨ **Novidades do Sistema de Temas v2:**
> - Campos de layout mais enxutos e padronizados
> - Escala independente para layout (`DPI × UIScale`) e fontes (`UIScale`)
> - Estrutura mais simples para criar e editar seus próprios temas pelo editor visual

---

## ⚙️ Arquivo de Configuração (`settings.json`)

| Campo | Descrição |
|---|---|
| `Skin` | Nome do tema atual |
| `PanelWidth` | Largura do painel (suportada nos modos vertical e horizontal) |
| `UIScale` | Fator de escala da interface |
| `Opacity` | Opacidade da janela (`0.1` ~ `1.0`) |
| `Language` | Idioma ativo (detecção automática pelo sistema ou escolha manual) |
| `TopMost` | Manter janela sempre no topo |
| `AutoStart` | Iniciar automaticamente com o Windows |
| `AutoHide` | Ocultar automaticamente ao encostar nas bordas da tela |
| `ClampToScreen` | Impedir que a janela saia da área visível da tela |
| `ClickThrough` | Ativar modo de clique transparente |
| `RefreshMs` | Intervalo de atualização em milissegundos |
| `AnimationSpeed` | Velocidade da animação de transição dos valores |
| `HorizontalMode` | Alterna entre modo Painel (vertical) e modo Barra (horizontal) |
| `PreferredNetwork` | Adaptador de rede preferido (vazio = automático) |
| `PreferredDisk` | Unidade de disco preferida (vazio = automático) |
| `MonitorItems` | Lista de métricas monitoradas, visibilidade, rótulos e ordenação |

---

## 📚 Documentação Técnica (pt-BR)

- [Guia de Desenvolvimento de Plugins](./docs/pt-BR/PLUGIN_DEV_GUIDE.md)
- [Guia de Desenvolvimento do Módulo de Configurações](./docs/pt-BR/SETTINGS_DEV_GUIDE.md)
- [Arquitetura de Serviços de Hardware](./docs/pt-BR/HARDWARE_ARCHITECTURE.md)
- [Notas de Lançamento v1.3.7](./docs/pt-BR/CHANGELOG-1.3.7.md)

---

## 🧩 Visão Geral da Arquitetura

| Arquivo | Responsabilidade |
|---|---|
| `MainForm_Transparent.cs` | Janela principal, arraste, bandeja, ocultação automática, opacidade e posição |
| `UIController.cs` | Carregamento de tema, escala DPI/UIScale, reconstrução de layout e ciclo de atualização |
| `UIRenderer.cs` | Renderizador do modo vertical (grupos, barras e textos) |
| `HorizontalRenderer.cs` | Renderizador do modo barra horizontal (layout em duas linhas) |
| `UILayout.cs` | Cálculo dinâmico do layout vertical |
| `HorizontalLayout.cs` | Cálculo de largura das colunas e do painel horizontal |
| `ThemeManager.cs` | Carregamento de temas, conversão de cores e construção de fontes |
| `LanguageManager.cs` | Carregamento multilíngue, resolução de cultura e acesso por chaves |
| `HardwareMonitor.cs` | Coleta de dados de CPU/GPU/MEM/NET/DISK e seleção inteligente de dispositivos |
| `AutoStart.cs` | Gerenciamento de tarefa agendada para inicialização automática |
| `UpdateChecker.cs` | Verificação de atualizações com fallback entre GitHub e espelhos |
| `AboutForm.cs` | Janela "Sobre o LiteMonitor" |

---

## 🛠️ Instruções de Compilação

### Requisitos
- Windows 10 / 11
- .NET 8 SDK
- Visual Studio 2022 ou JetBrains Rider

### Comandos de Compilação
```bash
git clone https://github.com/Diorser/LiteMonitor.git
cd LiteMonitor
dotnet build -c Release
```

Executável gerado:
```
/bin/Release/net8.0-windows/LiteMonitor.exe
```

---

## 📄 Licença
Este projeto é distribuído sob a **Licença MIT**, livre para uso pessoal e comercial, modificação e redistribuição.

---

## 📬 Contato
**Autor:** Diorser  
**Repositório Oficial:** [https://github.com/Diorser/LiteMonitor](https://github.com/Diorser/LiteMonitor)
