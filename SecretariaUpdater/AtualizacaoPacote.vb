Option Strict On
Option Infer On

Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json
Imports System.Security.Cryptography
Imports System.Security.Cryptography.X509Certificates

Friend Module AtualizacaoPacote
    Friend Const NomeAplicativo As String = "Secretaria.exe"
    Friend Const NomeAtualizador As String = "SecretariaUpdater.exe"
    Friend Const NomeCertificado As String = "SecretariaAtualizacao.cer"
    Friend Const NomeManifesto As String = "versao.json"
    Friend Const ArgumentoReabertura As String = "--apos-atualizacao"
    Private Const NomeExecutavelPreparado As String = "Secretaria.novo.exe"

    <DataContract>
    Friend NotInheritable Class Manifesto
        <DataMember(Name:="versao", IsRequired:=True)>
        Public Property Numero As String
        <DataMember(Name:="assinatura", IsRequired:=True)>
        Public Property Assinatura As String

        Friend Function ObterVersao() As Version
            Dim versao As Version = Nothing
            If Not Version.TryParse(Numero, versao) OrElse versao.Revision < 0 OrElse
                Not String.Equals(Numero, versao.ToString(), StringComparison.Ordinal) Then
                Throw New InvalidDataException("A versão da atualização deve ter quatro componentes numéricos.")
            End If
            Return versao
        End Function
    End Class

    Friend Function LerManifesto(caminho As String) As Manifesto
        Using arquivo = File.OpenRead(caminho)
            If arquivo.Length > 16384 Then Throw New InvalidDataException("O arquivo de versão é inválido.")
            Dim manifesto = DirectCast(New DataContractJsonSerializer(GetType(Manifesto)).ReadObject(arquivo), Manifesto)
            If manifesto Is Nothing Then Throw New InvalidDataException("O arquivo de versão está vazio.")
            Return manifesto
        End Using
    End Function

    Friend Function VersaoDoExecutavel(caminho As String) As Version
        Dim info = FileVersionInfo.GetVersionInfo(caminho)
        Return New Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart)
    End Function

    Friend Function PastaPreparacao(instalacao As String, id As Guid) As String
        Return Path.Combine(instalacao, ".atualizacao-secretaria-" & id.ToString("N"))
    End Function

    Friend Function ExecutavelPreparado(pasta As String) As String
        Return Path.Combine(pasta, NomeExecutavelPreparado)
    End Function

    Friend Sub Preparar(instalacao As String, origem As String, id As Guid, manifesto As Manifesto)
        Dim pasta = PastaPreparacao(instalacao, id)
        Dim versao = manifesto.ObterVersao()
        Directory.CreateDirectory(pasta)
        Try
            File.Copy(Path.Combine(origem, $"Secretaria-{versao}.exe"), ExecutavelPreparado(pasta))
            ValidarExecutavel(ExecutavelPreparado(pasta), instalacao, manifesto)
            Dim serializador As New DataContractJsonSerializer(GetType(Manifesto))
            Using arquivo = File.Create(Path.Combine(pasta, NomeManifesto))
                serializador.WriteObject(arquivo, manifesto)
            End Using
        Catch
            LimparPreparacao(pasta)
            Throw
        End Try
    End Sub

    Friend Sub ValidarExecutavel(caminho As String, instalacao As String, manifesto As Manifesto)
        Dim assinatura = Convert.FromBase64String(manifesto.Assinatura)
        Using certificado As New X509Certificate2(Path.Combine(instalacao, NomeCertificado))
            Using chave = certificado.GetRSAPublicKey(), sha = SHA256.Create(), arquivo = File.OpenRead(caminho)
                If chave Is Nothing OrElse chave.KeySize < 2048 OrElse
                    Not chave.VerifyHash(sha.ComputeHash(arquivo), assinatura, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1) Then
                    Throw New InvalidDataException("A assinatura do executável não confere com o certificado da instalação.")
                End If
                If Not String.Equals(AssemblyName.GetAssemblyName(caminho).Name, "Secretaria", StringComparison.Ordinal) OrElse
                    Not VersaoDoExecutavel(caminho).Equals(manifesto.ObterVersao()) Then
                    Throw New InvalidDataException("O executável assinado não corresponde à versão publicada do Secretaria.")
                End If
            End Using
        End Using
    End Sub

    Friend Sub LimparPreparacao(pasta As String)
        Try
            File.Delete(ExecutavelPreparado(pasta))
            File.Delete(Path.Combine(pasta, NomeManifesto))
            If Directory.Exists(pasta) Then Directory.Delete(pasta)
        Catch ex As IOException
            Trace.TraceWarning("Limpeza da atualização: " & ex.Message)
        Catch ex As UnauthorizedAccessException
            Trace.TraceWarning("Limpeza da atualização: " & ex.Message)
        End Try
    End Sub
End Module
