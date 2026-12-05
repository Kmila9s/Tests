-- C24b: numeric_std 2008 find_leftmost/find_rightmost, and a concatenation `"0" & SIGNED(...)` that
-- keeps numeric_std's resize although float_pkg (visible) declares a resize with a body.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use ieee.float_pkg.all;

entity numeric_std_find is
end entity;

architecture sim of numeric_std_find is
  function short_divide (lx, rx : unsigned) return unsigned is
    constant stages       : integer := lx'high - rx'high;
    variable partial      : unsigned (lx'range);
    variable q            : unsigned (stages downto 0);
    variable partial_argl : signed (rx'high + 2 downto 0);
    variable partial_arg  : signed (rx'high + 2 downto 0);
  begin
    partial := lx;
    for i in stages downto 0 loop
      partial_argl := resize ("0" & signed (partial(lx'high downto i)), partial_argl'length);
      partial_arg := partial_argl - signed ("0" & rx);
      if (partial_arg (partial_arg'high) = '1') then
        q(i) := '0';
      else
        q(i) := '1';
        partial (lx'high+i-stages downto lx'high+i-stages-rx'high) := unsigned (partial_arg(rx'range));
      end if;
    end loop;
    return resize (q, lx'length);
  end function;
  signal a : unsigned(7 downto 0) := "00101100";
  signal b : signed(1 to 6) := "0-1010";
  signal c : unsigned(3 downto 0) := "0000";
  signal lx : unsigned(11 downto 0) := "101100000000";
  signal rx : unsigned(5 downto 0) := "100100";
  signal l1, r1, l2, r2, l3, r3 : integer := 99;
  signal qd : unsigned(11 downto 0);
begin
  process
  begin
    wait for 1 ns;
    l1 <= find_leftmost(a, '1');
    r1 <= find_rightmost(a, '1');
    l2 <= find_leftmost(b, '1');
    r2 <= find_rightmost(b, '0');
    l3 <= find_leftmost(c, '1');
    r3 <= find_rightmost(a + 1, 'H');
    qd <= short_divide(lx, rx);
    wait;
  end process;
end architecture;
