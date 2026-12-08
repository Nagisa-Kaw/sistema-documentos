Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Show-DistributionForm([string]$Title, [string]$Description, [object[]]$Fields) {
    $form = [Windows.Forms.Form]::new()
    $form.Text = $Title
    $height = [Math]::Clamp(180 + ($Fields.Count * 42), 300, 480)
    $form.ClientSize = [Drawing.Size]::new(690, $height)
    $form.StartPosition = 'CenterScreen'
    $form.MinimumSize = [Drawing.Size]::new(600, 300)
    $form.Font = [Drawing.Font]::new('Segoe UI', 10)
    $form.TopMost = $true

    $intro = [Windows.Forms.Label]::new()
    $intro.Text = $Description
    $intro.Dock = 'Top'
    $intro.Height = 76
    $intro.Padding = [Windows.Forms.Padding]::new(16, 10, 16, 0)
    $panel = [Windows.Forms.Panel]::new()
    $panel.Dock = 'Fill'
    $panel.AutoScroll = $true
    $table = [Windows.Forms.TableLayoutPanel]::new()
    $table.Dock = 'Top'
    $table.AutoSize = $true
    $table.ColumnCount = 2
    $table.Padding = [Windows.Forms.Padding]::new(16, 4, 16, 8)
    $null = $table.ColumnStyles.Add([Windows.Forms.ColumnStyle]::new('Percent', 42))
    $null = $table.ColumnStyles.Add([Windows.Forms.ColumnStyle]::new('Percent', 58))
    $controls = [ordered]@{}
    foreach ($field in $Fields) {
        $label = [Windows.Forms.Label]::new()
        $label.Text = $field[1]
        $label.AutoSize = $true
        $label.Anchor = 'Left'
        if ($field[2] -is [array]) {
            $control = [Windows.Forms.ComboBox]::new()
            $control.DropDownStyle = 'DropDownList'
            $control.Items.AddRange([object[]]$field[2])
            $control.SelectedIndex = 0
        } elseif ($field[2] -eq 'check') {
            $control = [Windows.Forms.CheckBox]::new()
            $control.Text = 'Confirmo esta autorización'
        } else {
            $control = [Windows.Forms.TextBox]::new()
            if ($field[2] -eq 'secret') { $control.UseSystemPasswordChar = $true }
            if ($field.Count -gt 3) { $control.Text = $field[3] }
        }
        $control.Dock = 'Fill'
        $control.Margin = [Windows.Forms.Padding]::new(3, 5, 3, 5)
        $controls.Add($field[0], $control)
        $table.Controls.Add($label)
        $table.Controls.Add($control)
    }
    $buttons = [Windows.Forms.FlowLayoutPanel]::new()
    $buttons.Dock = 'Bottom'
    $buttons.Height = 50
    $buttons.FlowDirection = 'RightToLeft'
    $buttons.Padding = [Windows.Forms.Padding]::new(10, 6, 10, 0)
    foreach ($buttonSpec in @(@('Cancelar','Cancel'), @('Continuar','OK'))) {
        $button = [Windows.Forms.Button]::new()
        $button.AutoSize = $true
        $button.Text = $buttonSpec[0]
        $button.DialogResult = $buttonSpec[1]
        $buttons.Controls.Add($button)
        if ($buttonSpec[1] -eq 'OK') { $form.AcceptButton = $button } else { $form.CancelButton = $button }
    }
    $panel.Controls.Add($table)
    $form.Controls.Add($panel)
    $form.Controls.Add($buttons)
    $form.Controls.Add($intro)
    try {
        if ($form.ShowDialog() -ne 'OK') { throw 'El operador canceló la configuración.' }
        $values = @{}
        foreach ($key in $controls.Keys) {
            $inputControl = $controls[$key]
            $values[$key] = if ($inputControl -is [Windows.Forms.CheckBox]) { $inputControl.Checked } else { $inputControl.Text }
        }
        return $values
    } finally {
        foreach ($inputControl in $controls.Values) {
            if ($inputControl -is [Windows.Forms.TextBox]) { $inputControl.Clear() }
        }
        $form.Dispose()
    }
}

function Get-DistributionInitialInput {
    $profile = Show-DistributionForm 'SistemaDocs · Entorno' 'Laboratorio usa datos de prueba, HTTPS local y una CA temporal instalada en esta máquina. Institucional requiere DNS y un certificado de confianza.' (
        ,@('Profile','Entorno',@('Laboratorio local','Institucional')))
    $site = Show-DistributionForm 'SistemaDocs · Institución' 'Elige la modalidad y el nombre de la primera institución.' @(
        @('Mode','Modalidad',@('Independiente','Central')),
        @('Institution','Nombre de la primera institución','text'))
    if ($profile.Profile -eq 'Laboratorio local') {
        $tls = @{WebUrl='https://localhost:7443'; ApiUrl='https://localhost:7444'; Bind='127.0.0.1'}
        $engine = Show-DistributionForm 'SistemaDocs · Base de datos' 'MySQL dedicado instala un servicio de MySQL en esta máquina con una base vacía. Supabase usa una base PostgreSQL en la nube, nueva o con datos de SistemaDocs.' (
            ,@('Engine','Base de datos',@('MySQL dedicado de SistemaDocs',$supabaseEngine)))
        $engine.ConfirmEmpty = $true
    } else {
        $tls = Show-DistributionForm 'SistemaDocs · HTTPS institucional' 'Indica los orígenes que usarán los clientes y un PFX válido para ambos. Windows debe confiar en la CA.' @(
        @('WebUrl','Origen HTTPS de la Web','text'),
        @('ApiUrl','Origen HTTPS de la API','text'),
        @('Bind','Dirección IPv4 de escucha','text','127.0.0.1'),
        @('Pfx','Ruta absoluta del PFX','text'),
        @('PfxPassword','Contraseña del PFX','secret'))
        $engine = Show-DistributionForm 'SistemaDocs · Base de datos' 'La opción dedicada instala un servicio de MySQL en esta máquina y prepara una base vacía. Con un servidor de TI, autoriza el uso exclusivo de una base nueva y vacía. Con Supabase, la autorización solo aplica si eliges una base vacía.' @(
            @('Engine','Base de datos',@('MySQL dedicado de SistemaDocs','MySQL gestionado por TI',$supabaseEngine)),
            @('ConfirmEmpty','Autorizo inicializar una base exclusiva vacía','check'))
    }
    $db = @{}
    if ($engine.Engine -eq $supabaseEngine) {
        $downloads = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Downloads\prod-ca-2021.crt'
        $supabase = Show-DistributionForm 'SistemaDocs · Supabase' 'En Supabase: Connect > Session pooler (URI) y Project Settings > Database > SSL Configuration > Download certificate. Elige si la base ya tiene datos de SistemaDocs o si está vacía.' @(
            @('SupabaseMode','Uso de la base',@($supabaseConnect,$supabaseFresh)),
            @('SupabaseUri','URI de Session pooler (postgresql://...)','text'),
            @('RuntimePassword','Contraseña de la base','secret'),
            @('SupabaseCa','Ruta del certificado de Supabase (.crt)','text',$downloads))
        $db = ConvertFrom-DistributionSupabaseUri $supabase.SupabaseUri
        $db.SupabaseMode = $supabase.SupabaseMode
        $db.RuntimePassword = $supabase.RuntimePassword
        $db.SupabaseCa = $supabase.SupabaseCa.Trim().Trim('"')
        if ($db.SupabaseMode -eq $supabaseConnect) { $engine.ConfirmEmpty = $true }
    }
    if (-not $engine.ConfirmEmpty) { throw 'Se requiere autorización para inicializar una base exclusiva vacía.' }
    if ($engine.Engine -eq 'MySQL gestionado por TI') {
        $db = Show-DistributionForm 'SistemaDocs · MySQL de TI' 'Proporciona la base vacía, dos cuentas dedicadas y, para MySQL remoto, la CA en formato PEM.' @(
        @('DbHost','Servidor MySQL','text','127.0.0.1'),
        @('DbPort','Puerto MySQL','text','3306'),
        @('Database','Base exclusiva con prefijo sd_','text'),
        @('MySqlCa','Ruta de la CA MySQL remota','text'),
        @('RuntimeUser','Usuario de operación','text'),
        @('RuntimePassword','Contraseña de operación','secret'),
        @('MigrationUser','Usuario de migración','text'),
        @('MigrationPassword','Contraseña de migración','secret'))
    }
    if ($db['SupabaseMode'] -eq $supabaseConnect) {
        # La base ya tiene cuentas: no se crea administrador ni institución.
        return $profile + $site + $tls + $engine + $db
    }
    $admin = Show-DistributionForm 'SistemaDocs · Administrador inicial' 'La cuenta tiene acceso global. Usa 12 caracteres o más, con mayúscula, minúscula, número y símbolo. El sistema exigirá cambiar la contraseña temporal al ingresar.' @(
        @('AdminEmail','Correo del administrador','text'),
        @('AdminPassword','Contraseña temporal','secret'),
        @('RepeatPassword','Repite la contraseña temporal','secret'),
        @('ConfirmGlobal','Acceso global a las instituciones','check'))
    return $profile + $site + $tls + $engine + $db + $admin
}

function Get-DistributionBackupInput {
    Show-DistributionForm 'SistemaDocs · Respaldo previo' 'La actualización detendrá temporalmente la Web y la API. El respaldo contiene datos privados y permanecerá en ProgramData. Indica las herramientas y la cuenta de respaldo.' @(
        @('BinDirectory','Carpeta de mysql.exe y mysqldump.exe','text'),
        @('User','Usuario de respaldo dedicado','text'),
        @('Password','Contraseña de respaldo','secret'))
}

