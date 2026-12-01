# Atualização do Secretaria

O atualizador instala exclusivamente o arquivo Secretaria.exe. Use esse canal para publicações compatíveis com as DLLs e a configuração presentes nas estações.

## Instalação inicial

1. Compile o projeto principal e o projeto SecretariaUpdater em Release no Visual Studio. Os dois executáveis ficam em Project\bin\Debug, a pasta compartilhada de saída.
2. Na máquina de publicação, selecione um certificado RSA com chave privada de pelo menos 2048 bits. Se precisar criar um certificado exclusivo para esse canal, execute no PowerShell do Windows:

   ```powershell
   $certificadoSecretaria = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Atualizações Secretaria' -KeyAlgorithm RSA -KeyLength 3072 -CertStoreLocation 'Cert:\CurrentUser\My'
   Export-Certificate -Cert $certificadoSecretaria -FilePath .\SecretariaAtualizacao.cer
   ```

3. Instale uma vez o Secretaria.exe com suporte à atualização (1.0.0.1 ou superior), o SecretariaUpdater.exe e o certificado público SecretariaAtualizacao.cer lado a lado na instalação local. As estações precisam de permissão de escrita na pasta da instalação para realizar a troca. Guarde a chave privada com o responsável pelas publicações.
4. Crie a pasta `\\SERVIDOR\Gerenciador\Atualizacoes\Secretaria`. O aplicativo usa o servidor da conexão geral ou, quando esse campo está vazio, o servidor da conexão do AME. Conceda leitura às estações e escrita ao responsável por publicar.

## Publicação

Na máquina de desenvolvimento, dê dois cliques em Publicar Secretaria.cmd. O comando consulta a pasta de atualizações, aproveita a versão local se ela ainda estiver disponível para publicação e incrementa AssemblyFileVersion quando precisar de um número novo. Ele compila em Release / Any CPU e abre o executável da pasta Project\bin\Debug para teste.

Após testar, digite no terminal a versão mostrada no título para confirmar a publicação. Pressione Enter para encerrar com o executável apenas na máquina local. O comando busca a chave privada na conta do Windows da máquina de desenvolvimento usando o certificado público SecretariaAtualizacao.cer na pasta OCI App da Área de Trabalho. A pasta de distribuição padrão é \\10.32.157.22\Gerenciador\Atualizacoes\Secretaria.

Use a publicação automática para instalações que utilizem o executável Any CPU e as dependências compatíveis. Para apenas preparar o executável, rode Preparar-Publicacao.ps1 com -SomenteCompilar. Os parâmetros -PastaPublicacao e -CaminhoCertificado permitem apontar para outro destino e outro arquivo público.

Para publicar manualmente um executável de uma versão já preparada, execute na raiz da solução, com o certificado de publicação da sua conta:

```powershell
$certificadoSecretaria = Get-Item 'Cert:\CurrentUser\My\IMPRESSAO_DIGITAL_DO_CERTIFICADO'
.\SecretariaUpdater\Publicar-Secretaria.ps1 -Executavel .\Project\bin\Debug\Secretaria.exe -PastaPublicacao '\\SERVIDOR\Gerenciador\Atualizacoes\Secretaria' -Certificado $certificadoSecretaria
```

O script publica o executável com nome versionado e anuncia a versão no versao.json depois da cópia. A assinatura RSA do executável é registrada no JSON e conferida com o certificado público da instalação. Preserve os executáveis publicados enquanto houver estações que possam estar copiando uma versão anunciada.

O atualizador aguarda o fechamento, guarda a versão anterior em Secretaria.exe.anterior e reabre o aplicativo. Para voltar manualmente, feche todas as instâncias e copie o arquivo Secretaria.exe.anterior por cima de Secretaria.exe na pasta da instalação.
