# Add-in "Comprimento da Rosca" para Autodesk Inventor

Adiciona o botão **Comprimento da Rosca** em **Ferramentas › Roscas** (ambientes de Peça e Montagem) para mudar o comprimento de barras roscadas — por exemplo, de 400 mm para 350 mm — sem abrir cada peça.

## O que ele faz

| Situação | Comportamento |
|---|---|
| Peça aberta (ou editada dentro da montagem) | Altera o comprimento dessa peça. |
| Montagem **com** barras selecionadas | Altera só as selecionadas. Pode **criar uma peça nova** (ex.: `Barra_M12x400.ipt` → `Barra_M12x350.ipt`) e trocar apenas essas ocorrências, mantendo 400 mm no resto. Se a peça de 350 já existir, ela é reaproveitada. |
| Montagem **sem** seleção | Lista todas as peças com comprimento atual de 400 mm (valor ajustável) para alterar de uma vez. |

Também:
- Troca o "400" no **Part Number** e na **Descrição** pelo novo valor, para a lista de peças ficar certa.
- Aceita seleção de faces/arestas ou de submontagens inteiras.
- Tudo vira **um único Desfazer** (Ctrl+Z), exceto quando cria peças novas.

### Como ele acha o comprimento
1. Parâmetro com nome `Comprimento`, `Comprimento_Rosca`, `Comp`, `L`, `Length`, `Len` ou `G_L`.
2. Se não houver, qualquer parâmetro de comprimento igual ao valor do filtro (400 mm).

**Dica:** nos modelos de barra, renomeie a cota da extrusão para `Comprimento` e use a rosca com **"Comprimento total"** marcado — assim a rosca acompanha a barra automaticamente.

### Limitações
- Peças do **Content Center** padrão e membros de **iPart** são somente leitura: o add-in avisa e pula. Para o Content Center, use *Trocar tamanho* ou insira a barra como *Personalizada*.
- Mudar a peça sem criar cópia altera **todas** as montagens que usam aquele arquivo.
- Em barras dentro de submontagens, a troca é feita na submontagem (vale para todas as instâncias dela).
- Com Vault, faça check-out dos arquivos antes.

## Como compilar e instalar

Requisitos: Visual Studio 2022 (ou .NET SDK 8) e o Inventor instalado na mesma máquina.

1. Abra `RoscaAddin.csproj`. Se sua versão não for 2026, troque `InventorVersion` no topo do arquivo (2025+ usa .NET 8; 2024 ou anterior usa .NET Framework 4.8 automaticamente).
2. **Feche o Inventor** e compile em *Release*:
   ```
   dotnet build -c Release -p:InventorVersion=2026
   ```
3. A compilação copia `RoscaAddin.dll` e `RoscaAddin.addin` para
   `C:\ProgramData\Autodesk\ApplicationPlugins\RoscaAddin\`
   (se der erro de permissão, copie esses dois arquivos manualmente para essa pasta).
4. Abra o Inventor. O botão aparece em **Ferramentas › Roscas**. Se não aparecer, veja em **Ferramentas › Suplementos** se "Comprimento de Roscas" está carregado.

Para desinstalar, apague a pasta `C:\ProgramData\Autodesk\ApplicationPlugins\RoscaAddin`.

## Sem compilar: regra iLogic
`Alternativa_iLogic.iLogicVb` faz a versão simples (troca todas as barras de X mm por Y mm). Adicione como regra externa no navegador do iLogic e execute.
