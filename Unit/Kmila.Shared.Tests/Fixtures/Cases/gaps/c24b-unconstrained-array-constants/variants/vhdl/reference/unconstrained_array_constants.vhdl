-- Unconstrained array constants and array subtypes in a package body (C24b).
package psp is
  type real_vector is array (natural range <>) of real;
  type natural_vector is array (natural range <>) of natural;
  subtype real_vector_n is real_vector (0 to 3);
  function series(d : in natural_vector; initial_value : in real; number_of_values : in natural) return real_vector;
  function two_at(i : natural) return real;
  function eps_at(i : natural) return real;
  function two_len return natural;
end package;
package body psp is
  function series(d : in natural_vector; initial_value : in real; number_of_values : in natural) return real_vector is
    variable v : real_vector (0 to number_of_values);
    variable temp : real := initial_value;
    variable flag : boolean := true;
  begin
    for i in 0 to number_of_values loop
      v(i) := temp;
      for p in d'range loop
        if i = d(p) then
          flag := false;
          exit;
        end if;
      end loop;
      if flag then
        temp := temp / 2.0;
      end if;
      flag := true;
    end loop;
    return v;
  end function;
  constant TWO : real_vector := series(natural_vector'(100, 90), 1.0, 3);
  constant EPS : real_vector_n := (0.5, 0.25, 0.125, 0.0625);
  function two_at(i : natural) return real is begin return TWO(i); end function;
  function eps_at(i : natural) return real is begin return EPS(i); end function;
  function two_len return natural is begin return TWO'length; end function;
end package body;
use work.psp.all;
entity unconstrained_array_constants is
end entity;
architecture sim of unconstrained_array_constants is
  signal a, b, c : real := 0.0;
  signal n : integer := 0;
begin
  process
  begin
    wait for 1 ns;
    a <= two_at(2);
    b <= eps_at(3);
    c <= two_at(3) + eps_at(1);
    n <= two_len;
    wait;
  end process;
end architecture;
