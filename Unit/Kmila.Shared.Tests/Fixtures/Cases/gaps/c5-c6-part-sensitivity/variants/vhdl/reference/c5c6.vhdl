-- C5/C6: sensitivity to a part of a signal (an element, a slice, a record field),
-- in a wait on, a wait on ... until, and a process sensitivity list.
library ieee;
use ieee.std_logic_1164.all;

entity c5c6 is
end entity;

architecture sim of c5c6 is
  type pair is record
    lo, hi : std_logic;
  end record;
  signal v      : std_logic_vector(3 downto 0) := "0000";
  signal r      : pair := ('0', '0');
  signal w      : std_logic := '0';
  signal n_elem : integer := 0;
  signal n_mix  : integer := 0;
  signal n_cond : integer := 0;
  signal n_list : integer := 0;
  signal y      : std_logic := '0';
  signal z      : std_logic_vector(1 downto 0) := "00";
begin
  -- only v(0) changing wakes it
  elem : process
  begin
    wait on v(0);
    n_elem <= n_elem + 1;
  end process;

  -- a slice, a record field and a whole signal
  mix : process
  begin
    wait on v(2 downto 1), r.hi, w;
    n_mix <= n_mix + 1;
  end process;

  -- a part with a condition
  cond : process
  begin
    wait on v(3) until v(3) = '1';
    n_cond <= n_cond + 1;
  end process;

  -- sensitivity list with selected names
  list : process (r.lo, v(1))
  begin
    y <= r.lo xor v(1);
    n_list <= n_list + 1;
  end process;

  slice : process (v(3 downto 2))
  begin
    z <= v(3 downto 2);
  end process;

  stim : process
  begin
    wait for 1 ns; v <= "0001";   -- v(0)
    wait for 1 ns; v <= "0011";   -- v(1)
    wait for 1 ns; v <= "0010";   -- v(0)
    wait for 1 ns; v <= "1010";   -- v(3)
    wait for 1 ns; r.lo <= '1';
    wait for 1 ns; r.hi <= '1';
    wait for 1 ns; w <= '1';
    wait for 1 ns; v <= "0110";   -- v(3), v(2)
    wait for 1 ns; v <= "1110";   -- v(3)
    wait for 1 ns; v(0) <= '1'; r.lo <= '0';
    wait;
  end process;
end architecture;
