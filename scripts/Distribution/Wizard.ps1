Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Show-DistributionForm([string]$Title, [string]$Description, [object[]]$Fields) {
    $form = [Windows.Forms.Form]::new()
    $form.Text = $Title
    $form.ClientSize = [Drawing.Size]::new(760, 630)
    $form.StartPosition = 'CenterScreen'
    $form.MinimumSize = [Drawing.Size]::new(680, 500)
    $form.Font = [Drawing.Font]::new('Segoe UI', 10)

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
    $site = Show-DistributionForm 'SistemaDocs · Servidor y HTTPS' 'Elige la modalidad, los orígenes que usarán los clientes y un PFX válido para ambos. Windows debe confiar en la CA.' @(
        @('Mode','Modalidad',@('Independiente','Central')),
        @('Institution','Nombre de la primera institución','text'),
        @('WebUrl','Origen HTTPS de la Web','text'),
        @('ApiUrl','Origen HTTPS de la API','text'),
        @('Bind','Dirección IPv4 de escucha','text','127.0.0.1'),
        @('Pfx','Ruta absoluta del PFX','text'),
        @('PfxPassword','Contraseña del PFX','secret'))
    $db = Show-DistributionForm 'SistemaDocs · MySQL' 'TI debe aprovisionar una base vacía exclusiva y dos cuentas con permisos distintos. Para MySQL remoto, proporciona la CA en PEM.' @(
        @('DbHost','Servidor MySQL','text','127.0.0.1'),
        @('DbPort','Puerto MySQL','text','3306'),
        @('Database','Base exclusiva con prefijo sd_','text'),
        @('MySqlCa','Ruta de la CA MySQL remota','text'),
        @('RuntimeUser','Usuario de operación','text'),
        @('RuntimePassword','Contraseña de operación','secret'),
        @('MigrationUser','Usuario de migración','text'),
        @('MigrationPassword','Contraseña de migración','secret'))
    $admin = Show-DistributionForm 'SistemaDocs · Administrador inicial' 'Esta cuenta podrá administrar todas las instituciones. Usa una cuenta nominativa. El sistema exigirá cambiar la contraseña temporal en el primer acceso.' @(
        @('AdminEmail','Correo del administrador','text'),
        @('AdminPassword','Contraseña temporal','secret'),
        @('RepeatPassword','Repite la contraseña temporal','secret'),
        @('ConfirmGlobal','Acceso global a las instituciones','check'))
    return $site + $db + $admin
}

function Get-DistributionBackupInput {
    Show-DistributionForm 'SistemaDocs · Respaldo previo' 'La actualización detendrá temporalmente la Web y la API. El respaldo contiene datos privados y permanecerá en ProgramData. Indica las herramientas y la cuenta de respaldo.' @(
        @('BinDirectory','Carpeta de mysql.exe y mysqldump.exe','text'),
        @('User','Usuario de respaldo dedicado','text'),
        @('Password','Contraseña de respaldo','secret'))
}

