Option Strict On
Option Infer On

Imports System.Diagnostics
Imports System.IO
Imports System.Threading
Imports System.Windows.Forms

Friend Module Program
    <STAThread>
    Friend Sub Main(args As String())
        Dim id As Guid
        Dim pid As Integer
        If args.Length <> 2 OrElse Not Integer.TryParse(args(0), pid) OrElse pid <= 0 OrElse
            Not Guid.TryParseExact(args(1), "N", id) Then Return

        Dim instalacao = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
        Dim aplicativo = Path.Combine(instalacao, NomeAplicativo)
        Dim pasta = PastaPreparacao(instalacao, id)
        Dim preparado = ExecutavelPreparado(pasta)
        Dim anterior = aplicativo & ".anterior"
        Dim aplicativoFechou = False
        Dim substituiu = False
        Dim mutexAdquirido = False

        Using bloqueio As New Mutex(False, "Global\Secretaria.Atualizacao.Executavel")
            Try
                If Not AguardarEncerramento(pid, aplicativo) Then
                    Throw New InvalidOperationException("O Secretaria ainda está aberto. Feche as janelas do programa e tente novamente.")
                End If
                aplicativoFechou = True

                Try
                    mutexAdquirido = bloqueio.WaitOne(0)
                Catch ex As AbandonedMutexException
                    mutexAdquirido = True
                End Try
                If Not mutexAdquirido Then
                    MessageBox.Show("Já existe uma atualização do Secretaria em andamento.", "Atualização do Secretaria",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Return
                End If

                Dim manifesto = LerManifesto(Path.Combine(pasta, NomeManifesto))
                Dim versaoNova = manifesto.ObterVersao()
                If versaoNova.CompareTo(VersaoDoExecutavel(aplicativo)) > 0 Then
                    ValidarExecutavel(preparado, instalacao, manifesto)
                    If TemOutraInstancia(aplicativo) Then
                        aplicativoFechou = False
                        Throw New InvalidOperationException("Outra janela do Secretaria está aberta. Feche-a e tente novamente.")
                    End If
                    File.Replace(preparado, aplicativo, anterior)
                    substituiu = True
                End If
                Reabrir(aplicativo, instalacao)
            Catch ex As Exception
                Dim mensagem = "Não foi possível atualizar o Secretaria." & Environment.NewLine & ex.Message
                Try
                    If substituiu Then
                        Dim copia = Path.Combine(pasta, "Secretaria.restauracao.exe")
                        Try
                            File.Copy(anterior, copia)
                            File.Replace(copia, aplicativo, Nothing)
                        Finally
                            File.Delete(copia)
                        End Try
                    ElseIf Not File.Exists(aplicativo) AndAlso File.Exists(anterior) Then
                        File.Copy(anterior, aplicativo)
                    End If

                    If aplicativoFechou AndAlso Not TemOutraInstancia(aplicativo) Then Reabrir(aplicativo, instalacao)
                Catch erroRecuperacao As Exception
                    mensagem &= Environment.NewLine & "Falha ao recuperar ou reabrir o aplicativo: " & erroRecuperacao.Message
                End Try
                MessageBox.Show(mensagem, "Atualização do Secretaria", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Finally
                LimparPreparacao(pasta)
                If mutexAdquirido Then bloqueio.ReleaseMutex()
            End Try
        End Using
    End Sub

    Private Function AguardarEncerramento(pid As Integer, aplicativo As String) As Boolean
        Try
            Using processo = Process.GetProcessById(pid)
                If processo.HasExited Then Return True
                If Not String.Equals(processo.MainModule.FileName, aplicativo, StringComparison.OrdinalIgnoreCase) Then
                    Throw New InvalidOperationException("O processo informado não corresponde à instalação do Secretaria.")
                End If
                Return processo.WaitForExit(60000)
            End Using
        Catch ex As ArgumentException
            Return True ' O programa já encerrou.
        Catch ex As InvalidOperationException When Not ExisteProcesso(pid)
            Return True
        End Try
    End Function

    Private Function ExisteProcesso(pid As Integer) As Boolean
        Try
            Using processo = Process.GetProcessById(pid)
                Return Not processo.HasExited
            End Using
        Catch ex As ArgumentException
            Return False
        End Try
    End Function

    Private Function TemOutraInstancia(aplicativo As String) As Boolean
        Dim processos = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(aplicativo))
        Try
            For Each processo In processos
                Try
                    If Not processo.HasExited AndAlso
                        String.Equals(processo.MainModule.FileName, aplicativo, StringComparison.OrdinalIgnoreCase) Then Return True
                Catch ex As System.ComponentModel.Win32Exception When processo.HasExited
                Catch ex As InvalidOperationException When processo.HasExited
                End Try
            Next
            Return False
        Finally
            For Each processo In processos
                processo.Dispose()
            Next
        End Try
    End Function

    Private Sub Reabrir(aplicativo As String, instalacao As String)
        Using processo = Process.Start(New ProcessStartInfo(aplicativo, ArgumentoReabertura) With {
            .WorkingDirectory = instalacao,
            .UseShellExecute = False
        })
            If processo Is Nothing Then Throw New IOException("O Windows não iniciou o Secretaria.")
        End Using
    End Sub
End Module
