# Notas de Lançamento do LiteMonitor 1.3.7

1. Corrigido o erro exibido quando a API de feriados retorna dados vazios; quando indisponível, passa a exibir automaticamente a contagem regressiva local para o Ano Novo.
2. Adicionado suporte explícito a etapas de fallback (`continue_on_error` / `skip_if_set`) no motor de plugins, corrigindo cache indevido de páginas HTML de erro e sobrescrita de estado após cancelamento.
3. Corrigida a limpeza de códigos de ações (como NASDAQ 100) no plugin de ações e ajustado o rótulo curto padrão de câmbio para exibir o par completo de moedas.
4. Corrigida a incompatibilidade entre unidades de capacidade e porcentagem em RAM/VRAM, unificando a formatação entre Painel Principal, Barra de Tarefas e Painel Web.
5. Corrigido o problema em que apelidos personalizados de grupos (`GroupAliases`) eram perdidos ao salvar novamente as configurações.
6. Melhorada a inicialização de sensores de GPU, seleção automática, mapeamento de ventoinhas e sincronização periódica de cache, além de corrigida condição de corrida ao reconstruir o mapa de sensores.
7. Melhorada a leitura e cálculo de fallback da frequência da CPU, filtrando amostras anômalas.
8. Melhorada a compatibilidade de WebSocket do servidor web, corrigida a autenticação com caracteres especiais na senha e adicionados limites contra requisições lentas ou incompletas.
9. Restaurada a validação padrão de certificados HTTPS do sistema no verificador de atualizações, instalador de drivers e demais clientes HTTP.

## Notas de Publicação
- É necessário atualizar o executável principal juntamente com os arquivos de configuração dos plugins do pacote; substituir apenas o JSON do plugin de feriados não habilita os novos recursos do motor.
- Publique e valide o pacote `1.3.7` antes de atualizar o `resources/version.json` e os manifestos online.
