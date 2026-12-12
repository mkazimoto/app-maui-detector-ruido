# Detector de Ruído

Aplicativo .NET MAUI que usa o microfone do dispositivo para acompanhar a intensidade sonora do ambiente em tempo real.

<img width="720" height="1600" alt="Screenshot_20261212_113353" src="https://github.com/user-attachments/assets/90b05aef-378f-464e-90ab-889fc5321209" />

## Recursos

- Medição da intensidade do áudio em dBFS, com indicador visual.
- Classificação do ambiente como silencioso, moderado ou com ruído elevado.
- Limite de alerta ajustável na tela.
- Solicitação de permissão do microfone durante o uso.
- Captura processada localmente; o app não grava nem envia o áudio.

> **Importante:** a leitura em dBFS é relativa ao nível digital do sinal do microfone. Ela não é uma medição calibrada em dB SPL e não substitui um sonômetro.

## Plataformas

O projeto define alvos para Android, iOS, Mac Catalyst e Windows. A disponibilidade de build e execução depende do sistema operacional e dos workloads MAUI instalados.

## Requisitos

- .NET 10 SDK e workload .NET MAUI para a plataforma desejada.
- Microfone disponível e permissão de uso concedida.
- Para Android, Android SDK e um dispositivo/emulador configurado.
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

## Permissões de microfone

As declarações de permissão estão configuradas para Android, iOS, Mac Catalyst e Windows. O sistema pode solicitar autorização na primeira tentativa de medição; o acesso também pode ser alterado nas configurações de privacidade do dispositivo.

## Tecnologias

- .NET MAUI
- [Plugin.Maui.Audio](https://www.nuget.org/packages/Plugin.Maui.Audio) para captura de áudio em streaming
