# Consulta online de solicitações CNES no Secretaria

No módulo CNES, abra **Cadastro > Solicitações CNES recebidas**. Clique em **Buscar solicitações** e filtre pelo protocolo ou pelo nome da unidade. Selecione uma solicitação e clique em **Ver detalhes**. As abas mostram as respostas da unidade e os profissionais do mesmo envio, associados pelo ID interno.

## Configuração institucional (por computador)

1. Na conta/projeto institucional autorizado, habilite a **Google Sheets API** e configure a tela de consentimento.
2. Crie ou reutilize um cliente **OAuth do tipo Aplicativo para computador**. Se o projeto estiver em teste, inclua somente a conta institucional autorizada como usuária de teste.
3. Salve o JSON do cliente como **%LOCALAPPDATA%\Secretaria\CNES\oauth-desktop.json** no perfil Windows autorizado. Não adicione o arquivo ao Git e não envie seu conteúdo por chat.
4. No primeiro acesso daquele usuário do Windows, selecione no navegador uma conta Google que já tenha acesso à planilha oficial. Depois disso, o token de autorização será reutilizado nas próximas aberturas do aplicativo. O aplicativo solicita apenas o escopo de leitura da API Sheets e não altera as permissões de compartilhamento.

A tela não cria cadastros no banco, não altera a planilha e não exporta nem mantém em disco uma cópia das respostas. O token OAuth é armazenado somente no perfil local do usuário do Windows em **%LOCALAPPDATA%\\Secretaria\\CNES\\oauth-tokens** para evitar novo login a cada abertura. Não copie essa pasta para outras máquinas, não a adicione ao Git e não a coloque em compartilhamento de rede.

Documentação oficial: https://developers.google.com/identity/protocols/oauth2/native-app
