$base = 'http://localhost:9090'
$endpoints = @(
    @('/health', 'health'),
    @('/health/ready', 'health/ready'),
    @('/api/websol/ejecutivos-cartera', 'ejecutivos-cartera'),
    @('/api/reportes/loteria/acumulacion?idDetalle=1153', 'loteria-acumulacion'),
    @('/api/reportes/sorteo/acumulacion?idDetalle=1', 'sorteo-acumulacion'),
    @('/api/reportes/sorteo/resultado', 'sorteo-resultado'),
    @('/api/reportes/loteria/resultado', 'loteria-resultado')
)
foreach ($ep in $endpoints) {
    $url = "$base$($ep[0])"
    $label = $ep[1]
    Write-Host "`n=== $label ==="
    try {
        $r = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 15 -ErrorAction Stop
        Write-Host "[PASS] HTTP $($r.StatusCode)"
        $body = $r.Content
        if ($body.Length -gt 300) { $body = $body.Substring(0,300) + '...(truncated)' }
        Write-Host $body
    } catch {
        $code = $_.Exception.Response.StatusCode.value__
        Write-Host "[FAIL] HTTP $code"
        try {
            $sr = [System.IO.StreamReader]::new($_.Exception.Response.GetResponseStream())
            $errBody = $sr.ReadToEnd(); $sr.Close()
            if ($errBody.Length -gt 300) { $errBody = $errBody.Substring(0,300) + '...(truncated)' }
            Write-Host $errBody
        } catch { Write-Host $_.Exception.Message }
    }
}
