# Detector de Ruído

Aplicativo .NET MAUI que usa o microfone do dispositivo para acompanhar a intensidade sonora do ambiente em tempo real.

<img width="720" height="1600" alt="Screenshot_20261212_113353" src="https://github.com/user-attachments/assets/90b05aef-378f-464e-90ab-889fc5321209" />

## Recursos

- Medição da intensidade do áudio em dBFS, com indicador visual.
- Gráfico em tempo real da intensidade sonora nos últimos 60 segundos da medição.
- Classificação do ambiente como silencioso, moderado ou com ruído elevado.
- Detecção experimental de sons de motocicleta com o modelo YAMNet.
- Limite de alerta ajustável na tela.
- Histórico local em SQLite das detecções de moto, com data, hora e intensidade do ruído.
- Solicitação de permissão do microfone durante o uso.
- Áudio analisado localmente; o app não grava nem envia as capturas.

> **Importante:** a leitura em dBFS é relativa ao nível digital do sinal do microfone. Ela não é uma medição calibrada em dB SPL e não substitui um sonômetro.
> A detecção de moto usa a classe `Motorcycle` do YAMNet, um classificador geral treinado com AudioSet; não é um detector especializado nem garante identificar todas as motos. O resultado deve ser validado em condições reais e pode confundir sons semelhantes.

## Detecção de motocicletas

O app analisa janelas de áudio de 0,96 segundo com o modelo [YAMNet ONNX](https://huggingface.co/andrelgomes/yamnet-onnx), usando o ONNX Runtime. O modelo e as classes são processados no dispositivo. O limite de detecção da classe `Motorcycle` é ajustável de 1% a 100% na tela e começa em 20%. Essa pontuação é um limiar de decisão do app, não uma probabilidade calibrada.

O modelo YAMNet está sob licença Apache-2.0. O arquivo ONNX incluído tem aproximadamente 16 MB.

Quando o YAMNet detecta uma moto, o app registra um alerta no banco SQLite local e exibe até os 20 registros mais recentes com data, hora e intensidade em dBFS. Uma detecção contínua gera apenas um registro; um novo alerta é criado após a moto deixar de ser identificada e ser detectada novamente.

## Plataformas

O projeto define alvos para Android, iOS, Mac Catalyst e Windows. A disponibilidade de build e execução depende do sistema operacional e dos workloads MAUI instalados.

## Requisitos

- .NET 10 SDK e workload .NET MAUI para a plataforma desejada.
- Microfone disponível e permissão de uso concedida.
- Para Android, Android 7.0 (API 24) ou superior, Android SDK e um dispositivo/emulador configurado.
- Para iOS e Mac Catalyst, um Mac com as ferramentas de desenvolvimento Apple.

Restaure os workloads necessários com:

```shell
dotnet workload restore
```

## Executar no Android

Conecte um aparelho com a depuração USB habilitada e autorizada, ou inicie um emulador. Na raiz do projeto, execute:

```shell
dotnet build DetectorBarulho.csproj -f net10.0-android -c Debug -t:Run
```

O alvo `Run` compila, instala e inicia o app no dispositivo usando o Fast Deployment do modo Debug. Para esse fluxo, prefira o alvo `Run` em vez de instalar manualmente o APK Debug: o Fast Deployment mantém assemblies separados do APK, e a instalação isolada do pacote pode impedir que o app inicie.

## Compilar para Windows

Em um ambiente Windows com o workload MAUI para Windows instalado:

```shell
dotnet build DetectorBarulho.csproj -f net10.0-windows10.0.19041.0
```

## Uso

1. Abra o app e toque em **Iniciar medição**.
2. Conceda acesso ao microfone quando solicitado.
3. Acompanhe o nível e ajuste o limite de alerta conforme necessário.
4. Toque em **Parar medição** para encerrar a captura.

O app também encerra a medição quando a tela é fechada.
O gráfico da linha do tempo é temporário: exibe apenas a sessão atual e não salva as amostras.

## Permissões de microfone

As declarações de permissão estão configuradas para Android, iOS, Mac Catalyst e Windows. O sistema pode solicitar autorização na primeira tentativa de medição; o acesso também pode ser alterado nas configurações de privacidade do dispositivo.

## Tecnologias

- .NET MAUI
- [Plugin.Maui.Audio](https://www.nuget.org/packages/Plugin.Maui.Audio) para captura de áudio em streaming
- [ONNX Runtime](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime) para inferência local com YAMNet
