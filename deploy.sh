#!/bin/bash
echo "============================================"
echo " FrontOffice ERP - Publish & Deploy Script"
echo "============================================"
echo ""

export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"

PROJECT_DIR="$(cd "$(dirname "$0")" && pwd)"
PUBLISH_DIR="$PROJECT_DIR/publish"

echo "Step 1: Publishing .NET 8 application..."
dotnet publish "$PROJECT_DIR/FrontOfficeERP.csproj" -c Release -o "$PUBLISH_DIR"

if [ $? -ne 0 ]; then
    echo "ERROR: Publish failed!"
    exit 1
fi

echo "Step 2: Creating upload directories..."
mkdir -p "$PUBLISH_DIR/wwwroot/uploads/pdf"
mkdir -p "$PUBLISH_DIR/wwwroot/uploads/excel"
mkdir -p "$PUBLISH_DIR/wwwroot/uploads/word"
mkdir -p "$PUBLISH_DIR/wwwroot/uploads/chat"
mkdir -p "$PUBLISH_DIR/logs"

echo "Step 3: Setting permissions..."
chmod -R 755 "$PUBLISH_DIR"
chmod -R 777 "$PUBLISH_DIR/wwwroot/uploads"
chmod -R 777 "$PUBLISH_DIR/logs"

echo ""
echo "============================================"
echo " PUBLISH COMPLETE!"
echo "============================================"
echo " Publish directory: $PUBLISH_DIR"
echo ""
echo " To run locally:"
echo "   cd $PUBLISH_DIR"
echo "   DOTNET_ROOT=$HOME/.dotnet dotnet FrontOfficeERP.dll --urls http://0.0.0.0:5000"
echo ""
echo " For IIS deployment:"
echo "   Copy 'publish' folder to IIS server"
echo "   Run deploy-iis.bat on Windows Server"
echo ""
echo " Default Login: admin / Admin@123"
echo "============================================"
