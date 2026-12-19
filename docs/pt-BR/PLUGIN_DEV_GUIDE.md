# Guia Completo de Desenvolvimento de Plugins do LiteMonitor (v1.0)

Bem-vindo ao sistema de plugins do LiteMonitor!

Este guia foi pensado para iniciantes e mostra como criar seus próprios plugins de monitoramento do zero. Você não precisa ser programador: basta conhecer o básico do formato JSON para começar.

> **Nota sobre APIs dos Plugins Integrados:**  
> Os plugins integrados `Crypto`, `Exchange`, `GitHub`, `ProxyLatency` e `UniversalAPI` utilizam APIs globais. Já os plugins `Bilibili`, `Hitokoto`, `Holiday`, `PublicIP`, `Stock`, `Weather` e `WeiboHot` consultam APIs upstream chinesas.

---

## 📚 Sumário

1. [O que é um plugin?](#1-o-que-é-um-plugin)
2. [Início Rápido: seu primeiro plugin](#2-início-rápido-seu-primeiro-plugin)
3. [Conceito Central: como os dados fluem?](#3-conceito-central-como-os-dados-fluem)
4. [Manual Detalhado de Configuração](#4-manual-detalhado-de-configuração)
   * [4.1 Meta (Informações Básicas)](#41-meta-informações-básicas)
   * [4.2 Inputs (Configuração do Usuário)](#42-inputs-configuração-do-usuário)
   * [4.3 Execution (Coleta de Dados)](#43-execution-coleta-de-dados)
   * [4.4 Extract (Extração de Dados)](#44-extract-extração-de-dados)
   * [4.5 Process (Transformação de Dados)](#45-process-transformação-de-dados)
   * [4.6 Outputs (Exibição dos Resultados)](#46-outputs-exibição-dos-resultados)
5. [Exemplos Práticos](#5-exemplos-práticos)
6. [Perguntas Frequentes (FAQ)](#6-perguntas-frequentes-faq)

---

## 1. O que é um plugin?

Um plugin do LiteMonitor é um **arquivo de texto `.json`** salvo no diretório `resources/plugins/`.
Ele informa ao aplicativo:
1. **Onde buscar os dados?** (por exemplo, consultar uma API de clima)
2. **Como tratar os dados?** (por exemplo, converter valores ou definir cores por limite)
3. **Como exibir os dados?** (por exemplo, mostrar `"São Paulo 25°C"` na barra de tarefas)

---

## 2. Início Rápido: seu primeiro plugin

Vamos criar o plugin mais simples possível: **exibir um texto fixo**.

**Passos:**
1. Crie o arquivo `Hello.json` dentro de `resources/plugins/`.
2. Cole o conteúdo abaixo e salve *(observação: remova os comentários `//` em arquivos JSON reais, pois JSON padrão não aceita comentários)*:

```json
{
  "id": "hello_world",
  "meta": {
    "name": "Olá Mundo",
    "version": "1.0",
    "author": "Você",
    "description": "Meu primeiro plugin"
  },
  "execution": {
    "type": "chain",
    "interval": 60,
    "steps": []
  },
  "outputs": [
    {
      "key": "msg",
      "label": "Demo",
      "format_val": "Hello World!",
      "unit": ""
    }
  ]
}
```
3. Reinicie o LiteMonitor.
4. Na aba **Plugins** das Configurações, ative o plugin **"Olá Mundo"** e clique em **Aplicar** — `"Hello World!"` aparecerá no painel de monitoramento.

---

## 3. Conceito Central: como os dados fluem?

Entender o **Context (Contexto / Pool de Variáveis)** é a chave para desenvolver plugins. Pense nele como uma "cesta de compras":

1. **Inputs (Entrada)**: As configurações preenchidas pelo usuário (como `city`) entram primeiro na cesta.
   * Cesta: `{ "city": "SaoPaulo" }`
2. **Execution & Extract (Coleta e Extração)**: O plugin consulta a API, extrai a temperatura `temp` e coloca na cesta.
   * Cesta: `{ "city": "SaoPaulo", "temp": "25" }`
3. **Process (Processamento)**: O plugin percebe que a temperatura é apenas um número, adiciona o símbolo e gera `temp_display`.
   * Cesta: `{ "city": "SaoPaulo", "temp": "25", "temp_display": "25°C" }`
4. **Outputs (Exibição)**: Por fim, o plugin lê `temp_display` da cesta e exibe na tela.

---

## 4. Manual Detalhado de Configuração

### 4.1 Meta (Informações Básicas)
Descreve o plugin na tela de configurações:

```json
"meta": {
  "name": "Monitor de Clima",
  "version": "1.0",
  "author": "Seu Nome",
  "description": "Obtém o clima em tempo real via WeatherAPI"
}
```

### 4.2 Inputs (Configuração do Usuário)
Define os campos editáveis na interface de configurações:

```json
"inputs": [
  {
    "key": "city",
    "label": "Nome da Cidade",
    "type": "text",
    "default": "Sao Paulo",
    "placeholder": "Digite a cidade",
    "scope": "target"
  }
]
```

**Sobre `scope` (Escopo):**
* `"target"` (**Recomendado**): Configuração individual por alvo. Você pode adicionar vários alvos no mesmo plugin (ex.: clima de duas cidades diferentes).
* `"global"`: Compartilhado por toda a instância do plugin (ex.: uma chave de API preenchida uma única vez).

### 4.3 Execution (Coleta de Dados)
Define como buscar os dados na rede.

**1. `api_json` (Requisição simples)**  
Modo mais simples: faz uma requisição HTTP e extrai campos JSON.

```json
"execution": {
  "type": "api_json",
  "url": "https://api.weather.com/v1/current",
  "method": "GET"
}
```

**2. `chain` (Requisições em cadeia / Modo avançado)**  
Executa múltiplas etapas sequenciais, ideal para fluxos com proxy, autenticação prévia, cache ou fallback.

```json
"execution": {
  "type": "chain",
  "interval": 60,
  "steps": [
    {
      "id": "step1",
      "url": "https://example.com/api",
      "proxy": "{{proxy_server}}",
      "cache_minutes": 0
    }
  ]
}
```

**Etapa de fallback após falha na fonte principal**

Uma etapa pode definir `"continue_on_error": true` para que a cadeia continue em caso de erro HTTP, timeout ou falha de extração. O padrão é `false` (interrompe a cadeia ao falhar). Quando ativado, qualquer alteração parcial feita pela etapa que falhou é descartada e as variáveis das etapas anteriores permanecem intactas; o cancelamento pelo usuário nunca dispara fallback.

A etapa de fallback pode definir `"skip_if_set": "rest"`: quando a fonte principal já tiver preenchido um valor não vazio em `rest` (inclusive `"0"`), o fallback é ignorado. A etapa de fallback em si deve manter `"continue_on_error": false` para que erros ainda sejam sinalizados caso todas as fontes falhem.

O plugin integrado `Holiday.json` utiliza esse recurso: primeiro consulta a API de feriados; se não houver dados ou a requisição falhar, acessa `native://newyear`, retornando `name` (Ano Novo), `date` (data gregoriana) e `rest` (dias corridos restantes) com base na data local da máquina.

### 4.4 Extract (Extração de Dados)
Extrai valores da resposta retornada pela API.

Suponha que a API retorne:
```json
{
  "location": { "name": "Sao Paulo" },
  "data": {
    "current": { "temp_c": 25.5 },
    "forecast": [ { "day": "Mon" }, { "day": "Tue" } ]
  },
  "rates": { "BRL": 5.45 }
}
```

**Sintaxe dos caminhos de extração:**

| Variável de Destino | Caminho JSON | Descrição |
| :--- | :--- | :--- |
| `"city_name"` | `"location.name"` | Propriedade aninhada de objeto |
| `"temperature"` | `"data.current.temp_c"` | Múltiplos níveis de aninhamento |
| `"tomorrow"` | `"data.forecast[1].day"` | Índice de array (iniciando em 0) |
| `"my_rate"` | `"rates.{{currency}}"` | **Caminho dinâmico**: se `currency` for `"BRL"`, extrai `rates.BRL` |
| `"raw_html"` | `"$"` | **Texto completo**: quando `response_format` é `"text"`, captura toda a resposta |

```json
"extract": {
  "temp": "data.current.temp_c",
  "city_name": "location.name"
}
```

### 4.5 Process (Transformação de Dados)
Após a extração, você pode transformar strings, mapear códigos ou calcular cores usando uma lista ordenada de etapas `process`:

**1. `regex_replace` (Substituição via Regex)**  
Remove caracteres indesejados ou reformata texto. O campo `to` aceita `{{variavel}}`.
```json
{
  "var": "temp_fixed",
  "source": "temp",
  "function": "regex_replace",
  "pattern": "(\\d+\\.\\d).*",
  "to": "$1"
}
```

**2. `regex_match` (Captura via Regex)**  
Extrai um grupo de captura de uma resposta em texto puro (`response_format: "text"`).
```json
{
  "var": "ip",
  "source": "raw_html",
  "function": "regex_match",
  "pattern": "Current IP Address: (\\d+\\.\\d+\\.\\d+\\.\\d+)",
  "to": "1"
}
```

**3. `threshold_switch` (Limiares de Cor)**  
Mapeia valores numéricos para códigos de cor: `"0"` = verde (normal), `"1"` = amarelo (alerta), `"2"` = vermelho (crítico).
```json
{
  "var": "color_state",
  "source": "cpu_usage",
  "function": "threshold_switch",
  "value_map": {
    "0": "0",
    "80": "1",
    "90": "2"
  }
}
```

**4. `map` (Dicionário de Mapeamento)**  
Converte códigos ou termos fixos em textos ou emojis amigáveis.
```json
{
  "var": "weather_icon",
  "source": "condition",
  "function": "map",
  "map": {
    "sunny": "☀️",
    "cloudy": "☁️",
    "rainy": "🌧️"
  }
}
```

**5. `resolve_template` (Resolução de Template)**  
Avalia placeholders `{{...}}` dentro de uma variável dinâmica gerada por `map`.
```json
{
  "var": "full_text",
  "source": "display_template",
  "function": "resolve_template"
}
```

### 4.6 Outputs (Exibição dos Resultados)
Define o que aparece no Painel Principal, Barra de Tarefas e Painel Web:

```json
"outputs": [
  {
    "key": "main",
    "label": "{{city_name}}",
    "short_label": "W",
    "format_val": "{{temp}}",
    "unit": "°C",
    "color": "{{color_state}}"
  }
]
```

**💡 Recursos Avançados de Template:**

1. **Fallback `??`**: `{{city_name ?? city ?? 'Carregando...'}}` — usa o primeiro valor não vazio da esquerda para a direita.
2. **Operador Ternário `? :`**: `{{proxy_server ? 'Latência Proxy' : 'Latência Local'}}` — escolhe entre dois valores ou literais conforme a variável existir e não estiver vazia.
3. **Variável Integrada `__latency__`**: tempo de resposta da última requisição HTTP em milissegundos (`ms`).

*Dica: envolva textos literais com aspas simples `'`.*

---

## 5. Exemplos Práticos

### Caso 1: Consulta Simples de IP Público (JSON)
```json
{
  "id": "public_ip",
  "meta": { "name": "IP Público", "version": "1.0", "author": "Demo" },
  "execution": {
    "type": "chain",
    "interval": 300,
    "steps": [
      {
        "id": "get_ip",
        "url": "https://api.ipify.org?format=json",
        "extract": { "ip": "ip" }
      }
    ]
  },
  "outputs": [
    { "key": "ip", "label": "IP Público", "format_val": "{{ip}}" }
  ]
}
```

### Caso 2: Clima com Geolocalização Automática (Cadeia + Cache + `skip_if_set`)
```json
{
  "id": "auto_weather",
  "meta": { "name": "Clima Automático", "version": "1.0", "author": "Demo" },
  "inputs": [
    { "key": "manual_city", "label": "Cidade (Opcional)", "type": "text", "placeholder": "Vazio = detecção automática" }
  ],
  "execution": {
    "type": "chain",
    "interval": 600,
    "steps": [
      {
        "id": "locate",
        "url": "http://ip-api.com/json",
        "skip_if_set": "manual_city",
        "cache_minutes": 60,
        "extract": { "city": "city" }
      },
      {
        "id": "weather",
        "url": "https://wttr.in/{{manual_city ?? city}}?format=j1",
        "extract": {
          "temp": "current_condition[0].temp_C",
          "desc": "current_condition[0].weatherDesc[0].value"
        }
      }
    ]
  },
  "outputs": [
    {
      "key": "main",
      "label": "{{manual_city ?? city}}",
      "format_val": "{{temp}}°C {{desc}}"
    }
  ]
}
```

### Caso 3: Taxa de Câmbio com Chave Dinâmica
```json
{
  "id": "exchange_rate",
  "meta": { "name": "Câmbio", "version": "1.0", "author": "Demo" },
  "inputs": [
    { "key": "target", "label": "Moeda de Destino", "default": "BRL", "scope": "target" }
  ],
  "execution": {
    "type": "chain",
    "interval": 60,
    "steps": [
      {
        "id": "fetch",
        "url": "https://api.frankfurter.app/latest?from=USD&to={{target}}",
        "extract": {
          "rate": "rates.{{target}}"
        }
      }
    ]
  },
  "outputs": [
    { "key": "rate", "label": "USD/{{target}}", "format_val": "{{rate}}" }
  ]
}
```

---

## 6. Perguntas Frequentes (FAQ)

**P: Por que aparece `"❌"` (Error)?**  
R: Normalmente indica falha de rede, timeout ou erro HTTP (4xx/5xx). Verifique a URL e a conectividade com a API.

**P: Por que aparece `"❓"` (Unknown)?**  
R: O caminho JSON em `extract` não correspondeu à estrutura retornada pela API, ou a resposta não era um JSON válido.

**P: Por que aparece `"⛔"` (Empty)?**  
R: O campo foi encontrado no JSON, mas seu valor estava vazio ou nulo.

**P: Alterei o arquivo `.json` e não atualizou. O que fazer?**  
R: Desative e reative o plugin em Configurações → Plugins (clicando em Aplicar), ou reinicie o LiteMonitor.

**P: Como localizar um plugin personalizado?**  
R: Para plugins integrados, o `PluginLocalization` consulta chaves `Plugins.<Id>.*` no arquivo de idioma ativo (`resources/lang/pt-br.json`, `en.json`, etc.). Plugins personalizados sem essas chaves usam diretamente os textos definidos no próprio `.json`.
