@echo OFF
echo ============================================
echo  FrontOffice ERP - IIS Deployment Script
echo ============================================
echo.

REM Check if running as Administrator
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: Please run this script as Administrator!
    pause
    exit /b 1
)

set SITE_NAME=FrontOfficeERP
set APP_POOL_NAME=FrontOfficeERPPool
set SITE_PATH=%~dp0

echo Step 1: Creating IIS Application Pool...
%systemroot%\system32\inetsrv\appcmd add apppool /name:%APP_POOL_NAME% /managedRuntimeVersion:v8.0 /managedPipelineMode:Integrated
echo Application Pool "%APP_POOL_NAME%" created.

echo Step 2: Creating IIS Website...
%systemroot%\system32\inetsrv\appcmd add site /name:%SITE_NAME% /physicalPath:%SITE_PATH% /bindings:http/*:5000:
%systemroot%\system32\inetsrv\appcmd set site /site.name:%SITE_NAME% /[path='/'].applicationPool:%APP_POOL_NAME%
echo Website "%SITE_NAME%" created on port 5000.

echo Step 3: Setting folder permissions...
icacls "%SITE_PATH%" /grant "IIS_IUSRS:(OI)(CI)M" /T
icacls "%SITE_PATH%\wwwroot\uploads" /grant "IIS_IUSRS:(OI)(CI)M" /T
icacls "%SITE_PATH%" /grant "IUSR:(OI)(CI)M" /T

echo.
echo ============================================
echo  DEPLOYMENT COMPLETE!
echo ============================================
echo  Website: %SITE_NAME%
echo  URL: http://localhost:5000
echo  App Pool: %APP_POOL_NAME%
echo.
echo  Default Login: admin / Admin@123
echo ============================================
echo.
pause
