# Group cumulative installer downloads by the ISO week each release was published.
# Draft releases have no publication date.
$cal = [Globalization.CultureInfo]::InvariantCulture.Calendar
gh api --paginate --slurp repos/dalby-md/OKF-Todo/releases |
  ConvertFrom-Json | ForEach-Object { $_ } | ForEach-Object { $_ } |
  Where-Object { -not $_.draft -and $_.published_at } |
  ForEach-Object {
    $d = ([datetimeoffset]$_.published_at).UtcDateTime.Date
    $dow = if ($d.DayOfWeek -eq 0) { 7 } else { [int]$d.DayOfWeek }
    $mon = $d.AddDays(1 - $dow); $thu = $mon.AddDays(3)
    $wk = $cal.GetWeekOfYear($thu, [Globalization.CalendarWeekRule]::FirstFourDayWeek, [DayOfWeek]::Monday)
    $dl = [long]($_.assets | Where-Object name -like '*.exe' | Measure-Object download_count -Sum).Sum
    [pscustomobject]@{
      Week = '{0}-W{1:D2}' -f $thu.Year, $wk
      Dates = '{0:yyyy-MM-dd}..{1:yyyy-MM-dd}' -f $mon, $mon.AddDays(6)
      Tag = $_.tag_name
      Downloads = $dl
    }
  } |
  Group-Object Week | Sort-Object Name -Descending |
  Select-Object @{N='Week';E={$_.Name}},
    @{N='Dates';E={$_.Group[0].Dates}},
    @{N='ExeDownloads';E={[long]($_.Group | Measure-Object Downloads -Sum).Sum}},
    @{N='Releases';E={($_.Group | ForEach-Object { "$($_.Tag) ($($_.Downloads))" }) -join ', '}} |
  Format-Table -AutoSize
