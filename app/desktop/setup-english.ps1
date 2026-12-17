# Run with uv and Python 3.12 installed. All dependencies stay in DevKit's ignored runtime folder.
# Model and voices from https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.1
# Kokoro-82M model card and license https://huggingface.co/hexgrad/Kokoro-82M
param([switch]$Cuda)
$ErrorActionPreference='Stop'
$dir=Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'runtime\speech-en'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
if(!(Test-Path -LiteralPath "$dir\venv\Scripts\python.exe")){
 uv venv --python 3.12 --no-python-downloads "$dir\venv"
 if($LASTEXITCODE){throw "venv failed"}
}
uv pip install --python "$dir\venv\Scripts\python.exe" --only-binary :all: kokoro-onnx==0.6.1
if($LASTEXITCODE){throw 'Dependencies failed'}
$assets=@{"kokoro-v1.0.onnx"="beb0d1848dee9a49da392cc3df26958d46cfa35d321edf434f52949153f0df3a";"voices-v1.0.bin"="bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d"}
foreach($name in $assets.Keys){
 $target=Join-Path $dir $name
 if(!(Test-Path -LiteralPath $target)){
  curl.exe --fail --location --silent --show-error --retry 2 --connect-timeout 16 --max-time 240 --output "$target.part" "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/$name"
  if($LASTEXITCODE -or (Get-FileHash -LiteralPath "$target.part").Hash -ne $assets[$name]){throw "File verification failed $name"}
  Move-Item -LiteralPath "$target.part" -Destination $target
 }
 if((Get-FileHash -LiteralPath $target).Hash -ne $assets[$name]){throw "Unexpected hash $name"}
 "Verified $name"
}
# Optional NVIDIA acceleration. Keep the CPU provider usable without CUDA.
if($Cuda){
 $gpu=Join-Path $dir 'cuda'
 uv pip install --only-binary :all: --no-deps --python "$dir\venv\Scripts\python.exe" --target $gpu --link-mode copy onnxruntime-gpu==1.23.2 nvidia-cudnn-cu12==9.6.0.74 nvidia-cufft-cu12==11.2.3.61 nvidia-cuda-runtime-cu12==12.6.77 nvidia-cublas-cu12==12.6.4.1
 if($LASTEXITCODE){throw "CUDA dependencies failed"}
}
