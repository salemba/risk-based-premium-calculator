import React, { Component } from 'react';
import axios from 'axios';

const LOCATIONS = [
  'London', 'Birmingham', 'Manchester', 'Leeds',
  'Sheffield', 'Edinburgh', 'Glasgow', 'Bristol', 'Cardiff', 'Other'
];

class QuoteForm extends Component {
  constructor(props) {
    super(props);
    this.state = {
      age: '',
      location: 'London',
      vehiclePowerBhp: ''
    };
  }

  // Fetch available locations from the API on mount
  componentDidMount() {
    axios.get('/api/premium/locations')
      .then(response => {
        // We already have the static list; just log to confirm API is alive
        console.log('Locations loaded from API:', response.data);
      })
      .catch(err => {
        console.warn('Could not load locations from API, using static list.', err);
      });
  }

  handleChange = (e) => {
    this.setState({ [e.target.name]: e.target.value });
  }

  handleSubmit = (e) => {
    e.preventDefault();

    const { age, location, vehiclePowerBhp } = this.state;
    const { onQuoteReceived, onError, onLoading } = this.props;

    if (!age || !vehiclePowerBhp) {
      onError('Please fill in all fields.');
      return;
    }

    const payload = {
      age: parseInt(age, 10),
      location: location === 'Other' ? 'Rural' : location,
      vehiclePowerBhp: parseInt(vehiclePowerBhp, 10)
    };

    onLoading(true);
    onError(null);

    axios.post('/api/premium/calculate', payload)
      .then(response => {
        onLoading(false);
        onQuoteReceived(response.data, payload);
      })
      .catch(err => {
        onLoading(false);
        const msg = err.response && err.response.data
          ? JSON.stringify(err.response.data)
          : err.message;
        onError(msg);
      });
  }

  render() {
    const { age, location, vehiclePowerBhp } = this.state;

    return (
      <form onSubmit={this.handleSubmit} style={styles.form}>
        <h2 style={styles.title}>Your Profile</h2>

        <div style={styles.field}>
          <label style={styles.label}>Driver Age</label>
          <input
            type="number"
            name="age"
            value={age}
            onChange={this.handleChange}
            min="18"
            max="100"
            placeholder="e.g. 35"
            style={styles.input}
          />
        </div>

        <div style={styles.field}>
          <label style={styles.label}>Location</label>
          <select
            name="location"
            value={location}
            onChange={this.handleChange}
            style={styles.input}
          >
            {LOCATIONS.map(loc => (
              <option key={loc} value={loc}>{loc}</option>
            ))}
          </select>
        </div>

        <div style={styles.field}>
          <label style={styles.label}>Vehicle Power (BHP)</label>
          <input
            type="number"
            name="vehiclePowerBhp"
            value={vehiclePowerBhp}
            onChange={this.handleChange}
            min="50"
            max="1000"
            placeholder="e.g. 120"
            style={styles.input}
          />
          <span style={styles.hint}>50 – 1,000 BHP</span>
        </div>

        <button type="submit" style={styles.button}>
          Get My Quote
        </button>
      </form>
    );
  }
}

// Inline styles — no CSS modules, no responsive units
const styles = {
  form: {
    background: '#f9f9f9',
    border: '1px solid #ddd',
    padding: '20px',
    borderRadius: '4px',
    width: '260px'
  },
  title: {
    fontSize: '16px',
    marginBottom: '16px',
    color: '#003366',
    borderBottom: '2px solid #ff6600',
    paddingBottom: '6px'
  },
  field: {
    marginBottom: '14px',
    display: 'flex',
    flexDirection: 'column'
  },
  label: {
    fontWeight: 'bold',
    marginBottom: '4px',
    fontSize: '12px',
    color: '#555'
  },
  input: {
    padding: '6px 8px',
    border: '1px solid #ccc',
    borderRadius: '3px',
    fontSize: '13px',
    width: '100%'
  },
  hint: {
    fontSize: '11px',
    color: '#999',
    marginTop: '2px'
  },
  button: {
    width: '100%',
    padding: '10px',
    background: '#003366',
    color: 'white',
    border: 'none',
    borderRadius: '3px',
    fontSize: '14px',
    cursor: 'pointer',
    marginTop: '6px'
  }
};

export default QuoteForm;
