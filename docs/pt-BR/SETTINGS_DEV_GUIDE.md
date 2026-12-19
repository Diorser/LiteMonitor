# Guia de Desenvolvimento do Módulo de Configurações do LiteMonitor

> **Importante:** Leia e siga estas diretrizes antes de modificar qualquer código relacionado às configurações do aplicativo.

---

## 1. Visão Geral da Arquitetura

O módulo de configurações utiliza o padrão **Draft-Commit (Rascunho-Confirmação)** para garantir segurança entre threads e consistência dos dados:

- **Configuração Ativa (`Settings.Load()`)**: Instância singleton global lida pelo aplicativo em execução. **Nunca modifique este objeto diretamente no código de UI.**
- **Configuração de Rascunho (`_draftCfg`)**: Ao abrir a janela de configurações, é criado um clone profundo (`DeepClone()`). Toda vinculação e edição de controles na interface deve apontar apenas para esse rascunho.
- **Fase de Confirmação (Commit)**: Ao clicar em **OK** ou **Aplicar**, o método `SettingsChanger.Merge` mescla as alterações do rascunho de volta na configuração ativa.

**Princípios Fundamentais:**
* **Isolamento**: O estado em edição na UI fica completamente isolado do estado em execução.
* **Atomicidade**: Todas as alterações são aplicadas em conjunto ou descartadas por completo ao cancelar.

---

## 2. Fluxo para Adicionar uma Nova Opção de Configuração

### Passo 1: Definir em `Settings.cs`
Adicione a propriedade pública padrão com valor inicial na classe `Settings`:
```csharp
public bool ShowSeconds { get; set; } = false; // Valor padrão
```

### Passo 2: Vincular na UI (ex.: `TaskbarPage.cs`)
Vincule o controle diretamente à propriedade `Config` da página (que aponta para o rascunho). **Não** crie métodos auxiliares específicos em `SettingsChanger`.

```csharp
// ✅ Correto (vinculação direta ao rascunho)
group.AddToggle(this, "Menu.ShowSeconds",
    () => Config?.ShowSeconds ?? false,
    v => { if (Config != null) Config.ShowSeconds = v; });

// ❌ Errado (não crie setters individuais em SettingsChanger)
// SettingsChanger.SetShowSeconds(Config, v);
```

### Passo 3: Tratar Dados de Runtime (Opcional)
Se a nova propriedade armazenar **estatísticas atualizadas em segundo plano** (como `RecordedMaxCpuPower` ou contadores de sessão):
1. Abra `src/Core/Actions/SettingsChanger.cs`.
2. Adicione o nome da propriedade à lista `runtimeProps` dentro de `Merge`.
3. **Motivo**: Evita que um rascunho antigo sobrescreva valores recém-atualizados pela thread de monitoramento.

---

## 3. Regras de Implementação

### ✅ Práticas Recomendadas (DOs)
* **Confie em `SettingsChanger.Merge`**: A reflexão cuida automaticamente da maioria dos tipos primitivos e strings.
* **Use `SettingsChanger.UpdateMonitorList`**: Para listas complexas como `MonitorItems`, utilize o helper existente para preservar rótulos dinâmicos (`DynamicLabel`, `DynamicTaskbarLabel`).
* **Atualize `AppActions`**: Se a configuração precisar de efeito imediato (reiniciar timers, recarregar tema, reiniciar servidor web), adicione a lógica em `AppActions.ApplyAllSettings`.

### ❌ Práticas Proibidas (DON'Ts)
* **Nunca** chame `Settings.Save()` dentro de páginas individuais (como `PluginPage` ou `TaskbarPage`). A persistência é atômica e centralizada em `SettingsForm`.
* **Nunca** altere diretamente o singleton ativo a partir da UI; use sempre a propriedade `Config` herdada de `SettingsPageBase`.
* **Nunca** adicione efeitos colaterais de UI dentro de `SettingsChanger`.

---

## 4. Boas Práticas

### Segurança contra `null`
Sempre verifique `Config != null` dentro de lambdas e eventos, pois a página pode ser construída antes de `SetContext` injetar o rascunho:
```csharp
v => { if (Config != null) Config.SomeProp = v; }
```

### Componentes de UI
Utilize `LiteSettingsGroup` e os extensores de `SettingsUIBuilder` (`AddToggle`, `AddCombo`, `AddComboPair`, `AddInt`, etc.) para manter consistência visual e suporte a DPI.

### Internacionalização (i18n)
* Nunca deixe strings de interface fixas no código. Use sempre `LanguageManager.T("Chave")`.
* Ao adicionar novas chaves, inclua as traduções correspondentes em `resources/lang/en.json` e `resources/lang/pt-br.json` (e mantenha o fallback em `LanguageManager.cs`).
* Para seletores com texto traduzido diferente do valor salvo (como `Menu.Language`), utilize `AddComboPair` em vez de `AddCombo`.

---

## 5. Solução de Problemas Comuns

* **P: Cliquei em Salvar e minha configuração voltou ao valor anterior.**  
  R: Verifique se a propriedade foi colocada acidentalmente em `runtimeProps` dentro de `SettingsChanger.cs`, ou se o controle foi vinculado ao objeto errado.

* **P: O valor mudou em `settings.json`, mas a interface não refletiu a mudança.**  
  R: Provavelmente faltou acionar a atualização em `AppActions.ApplyAllSettings`.

* **P: Erro de referência nula ao abrir as Configurações.**  
  R: Verifique se você acessou `Config` no construtor da página. Mova a leitura para `OnShow()` ou utilize lambdas avaliadas após `SetContext`.
