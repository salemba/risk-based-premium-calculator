import React, { Component } from 'react';
// Recharts 1.8.5 — old API, uses older component signatures
import {
  BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, Legend,
  PieChart, Pie, Cell,
  LineChart, Line,
  ResponsiveContainer
} from 'recharts';

const TIER_COLOURS = {
  Basic:    '#28a745',
  Standard: '#007bff',
  Premium:  '#fd7e14',
  Elite:    '#6f42c1'
};

const PIE_COLOURS = ['#003366', '#ff6600', '#28a745', '#dc3545', '#6c757d'];

class QuoteDashboard extends Component {
  constructor(props) {
    super(props);
    this.state = {
      locations: []
    };
  }

  // Old-style data fetch in componentDidMount — not using hooks / useEffect
  componentDidMount() {
    fetch('/api/premium/locations')
      .then(res => res.json())
      .then(data => this.setState({ locations: data }))
      .catch(err => console.error('Failed to fetch locations', err));
  }

  // Re-fetch if the result prop changes (class-component pattern)
  componentDidUpdate(prevProps) {
    if (prevProps.result !== this.props.result) {
      // In a hook-based component this would just be a dependency in useEffect
      console.log('New quote received, dashboard updated');
    }
  }

  render() {
    const { result, request } = this.props;
    const { locations } = this.state;

    if (!result) return null;

    const tierColour = TIER_COLOURS[result.insuranceTier] || '#333';

    // ---- Breakdown bar chart data ----
    const breakdownData = [
      { name: 'Base',          value: result.baseAmount },
      { name: 'Age Loading',   value: result.ageLoading },
      { name: 'Location',      value: result.locationLoading },
      { name: 'Power',         value: result.powerLoading },
      { name: 'Tier Adj.',     value: result.tierAdjustment },
      { name: 'Tax (12% IPT)', value: result.taxAmount }
    ];

    // ---- Pie chart data ----
    const pieData = [
      { name: 'Base Premium',  value: result.baseAmount },
      { name: 'Risk Loadings', value: result.ageLoading + result.locationLoading + result.powerLoading },
      { name: 'Tier Adj.',     value: Math.abs(result.tierAdjustment) },
      { name: 'Tax',           value: result.taxAmount }
    ];

    // ---- Monthly breakdown line chart ----
    const monthlyData = result.monthlyBreakdown
      ? result.monthlyBreakdown.map((val, i) => ({
          month: `M${i + 1}`,
          premium: val
        }))
      : [];

    // ---- Location comparison table (using fetched data) ----
    const locationRows = locations.map(loc => ({
      ...loc,
      estimatedMonthly: ((result.monthlyPremium / (
        request.location.toUpperCase() === loc.Name.toUpperCase() ? 1 : 1
      ))).toFixed(2)  // simplified — just show the multiplier context
    }));

    return (
      <div style={styles.container}>

        {/* ── Hero quote card ── */}
        <div style={{ ...styles.heroCard, borderLeft: `6px solid ${tierColour}` }}>
          <div style={styles.heroLeft}>
            <div style={styles.heroLabel}>Monthly Premium</div>
            <div style={styles.heroAmount}>£{result.monthlyPremium.toFixed(2)}</div>
            <div style={styles.heroSub}>£{result.annualPremium.toFixed(2)} per year (inc. 12% IPT)</div>
          </div>
          <div style={styles.heroRight}>
            <div style={{ ...styles.tierBadge, background: tierColour }}>
              {result.insuranceTier} Tier
            </div>
            <div style={styles.riskBand}>Risk Band: <strong>{result.riskBand}</strong></div>
            <div style={styles.profileSummary}>
              Age {request.age} &middot; {request.location} &middot; {request.vehiclePowerBhp} BHP
            </div>
          </div>
        </div>

        {/* ── Premium breakdown bar chart ── */}
        <div style={styles.section}>
          <h3 style={styles.sectionTitle}>Premium Breakdown</h3>
          {/* Fixed pixel width — not responsive */}
          <BarChart width={680} height={260} data={breakdownData}
            margin={{ top: 10, right: 20, left: 10, bottom: 5 }}>
            <CartesianGrid strokeDasharray="3 3" />
            <XAxis dataKey="name" tick={{ fontSize: 11 }} />
            <YAxis tickFormatter={v => `£${v}`} tick={{ fontSize: 11 }} />
            <Tooltip formatter={v => [`£${Number(v).toFixed(2)}`, 'Amount']} />
            <Bar dataKey="value" fill="#003366" />
          </BarChart>
        </div>

        {/* ── Pie chart + monthly line side by side ── */}
        <div style={styles.twoCol}>
          <div style={styles.section}>
            <h3 style={styles.sectionTitle}>Cost Composition</h3>
            <PieChart width={300} height={240}>
              <Pie
                data={pieData}
                cx={140}
                cy={110}
                innerRadius={55}
                outerRadius={90}
                dataKey="value"
                label={({ name, percent }) =>
                  `${name} (${(percent * 100).toFixed(0)}%)`}
                labelLine={false}
              >
                {pieData.map((entry, index) => (
                  <Cell key={`cell-${index}`} fill={PIE_COLOURS[index % PIE_COLOURS.length]} />
                ))}
              </Pie>
              <Tooltip formatter={v => `£${Number(v).toFixed(2)}`} />
            </PieChart>
          </div>

          <div style={styles.section}>
            <h3 style={styles.sectionTitle}>12-Month Payment Schedule</h3>
            <LineChart width={340} height={240} data={monthlyData}
              margin={{ top: 10, right: 20, left: 10, bottom: 5 }}>
              <CartesianGrid strokeDasharray="3 3" />
              <XAxis dataKey="month" tick={{ fontSize: 10 }} />
              <YAxis tickFormatter={v => `£${v}`} tick={{ fontSize: 10 }} />
              <Tooltip formatter={v => [`£${Number(v).toFixed(2)}`, 'Payment']} />
              <Legend />
              <Line type="monotone" dataKey="premium" stroke="#ff6600"
                strokeWidth={2} dot={{ r: 3 }} />
            </LineChart>
            <p style={styles.note}>* Month 1 includes £9.99 admin fee</p>
          </div>
        </div>

        {/* ── Location risk table ── */}
        {locationRows.length > 0 && (
          <div style={styles.section}>
            <h3 style={styles.sectionTitle}>Location Risk Multipliers</h3>
            <table style={styles.table}>
              <thead>
                <tr>
                  <th style={styles.th}>City</th>
                  <th style={styles.th}>Risk Multiplier</th>
                  <th style={styles.th}>Your Location</th>
                </tr>
              </thead>
              <tbody>
                {locationRows.map(loc => (
                  <tr key={loc.Name}
                    style={loc.Name.toUpperCase() === request.location.toUpperCase()
                      ? styles.activeRow : {}}>
                    <td style={styles.td}>{loc.Name}</td>
                    <td style={styles.td}>{loc.Multiplier}×</td>
                    <td style={styles.td}>
                      {loc.Name.toUpperCase() === request.location.toUpperCase() ? '✓' : ''}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {/* ── Raw numbers breakdown ── */}
        <div style={styles.section}>
          <h3 style={styles.sectionTitle}>Calculation Detail</h3>
          <table style={styles.table}>
            <tbody>
              <tr><td style={styles.td}>Base Premium</td>
                  <td style={styles.tdRight}>£{result.baseAmount.toFixed(2)}</td></tr>
              <tr><td style={styles.td}>Age Loading</td>
                  <td style={styles.tdRight}>+£{result.ageLoading.toFixed(2)}</td></tr>
              <tr><td style={styles.td}>Location Loading</td>
                  <td style={styles.tdRight}>+£{result.locationLoading.toFixed(2)}</td></tr>
              <tr><td style={styles.td}>Power Loading</td>
                  <td style={styles.tdRight}>+£{result.powerLoading.toFixed(2)}</td></tr>
              <tr><td style={styles.td}>Tier Adjustment ({result.insuranceTier})</td>
                  <td style={styles.tdRight}>
                    {result.tierAdjustment >= 0 ? '+' : ''}£{result.tierAdjustment.toFixed(2)}
                  </td></tr>
              <tr style={{ borderTop: '2px solid #ccc' }}>
                <td style={styles.td}><strong>Sub-total (ex. tax)</strong></td>
                <td style={styles.tdRight}>
                  <strong>£{(result.annualPremium - result.taxAmount).toFixed(2)}</strong>
                </td>
              </tr>
              <tr><td style={styles.td}>Insurance Premium Tax (12%)</td>
                  <td style={styles.tdRight}>+£{result.taxAmount.toFixed(2)}</td></tr>
              <tr style={{ background: '#eef4ff' }}>
                <td style={styles.td}><strong>Annual Total</strong></td>
                <td style={styles.tdRight}><strong>£{result.annualPremium.toFixed(2)}</strong></td>
              </tr>
              <tr style={{ background: '#003366', color: 'white' }}>
                <td style={{ ...styles.td, color: 'white' }}><strong>Monthly Premium</strong></td>
                <td style={{ ...styles.tdRight, color: 'white' }}>
                  <strong>£{result.monthlyPremium.toFixed(2)}</strong>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

      </div>
    );
  }
}

// All fixed pixel widths — no responsive design
const styles = {
  container: {
    width: '720px',
    fontFamily: 'Arial, sans-serif',
    fontSize: '13px'
  },
  heroCard: {
    display: 'flex',
    justifyContent: 'space-between',
    alignItems: 'center',
    background: '#f0f4ff',
    border: '1px solid #ccd6f6',
    borderRadius: '4px',
    padding: '16px 20px',
    marginBottom: '20px'
  },
  heroLeft: { flex: 1 },
  heroLabel: { fontSize: '12px', color: '#666', marginBottom: '4px' },
  heroAmount: { fontSize: '36px', fontWeight: 'bold', color: '#003366' },
  heroSub: { fontSize: '11px', color: '#888', marginTop: '4px' },
  heroRight: { textAlign: 'right' },
  tierBadge: {
    display: 'inline-block',
    color: 'white',
    padding: '4px 12px',
    borderRadius: '12px',
    fontSize: '13px',
    fontWeight: 'bold',
    marginBottom: '6px'
  },
  riskBand: { fontSize: '12px', color: '#555', marginBottom: '4px' },
  profileSummary: { fontSize: '11px', color: '#888' },
  section: {
    marginBottom: '24px',
    background: '#fff',
    border: '1px solid #e0e0e0',
    borderRadius: '4px',
    padding: '14px 16px'
  },
  sectionTitle: {
    fontSize: '14px',
    color: '#003366',
    marginBottom: '12px',
    paddingBottom: '6px',
    borderBottom: '1px solid #eee'
  },
  twoCol: {
    display: 'flex',
    gap: '16px',
    marginBottom: '0'
  },
  table: {
    width: '100%',
    borderCollapse: 'collapse',
    fontSize: '13px'
  },
  th: {
    background: '#003366',
    color: 'white',
    padding: '7px 10px',
    textAlign: 'left',
    fontSize: '12px'
  },
  td: {
    padding: '6px 10px',
    borderBottom: '1px solid #f0f0f0'
  },
  tdRight: {
    padding: '6px 10px',
    borderBottom: '1px solid #f0f0f0',
    textAlign: 'right'
  },
  activeRow: {
    background: '#fffbe6',
    fontWeight: 'bold'
  },
  note: {
    fontSize: '10px',
    color: '#999',
    marginTop: '6px'
  }
};

export default QuoteDashboard;
