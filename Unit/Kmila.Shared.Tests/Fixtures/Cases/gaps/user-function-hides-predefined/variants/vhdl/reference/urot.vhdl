-- v3.2.7 L5: a function the design declares hides the predefined one of the same name (LRM 12.3). This rotate_right
-- (a user's own, for bit_vector, no numeric_bit in sight) swaps the two halves whatever the amount; Kmila ran the
-- predefined rotate_right instead of its body, in simulation and in synthesis.
library ieee;
use ieee.numeric_bit.all;
entity urot is end entity;
architecture sim of urot is
  function rotate_right(vec : bit_vector(7 downto 0); amount : integer) return bit_vector is
  begin
    return vec(3 downto 0) & vec(7 downto 4);
  end function;
  signal v : bit_vector(7 downto 0) := "10010110";
  signal r1, r3 : bit_vector(7 downto 0) := (others => '0');
  signal u1 : unsigned(7 downto 0) := (others => '0');
begin
  process begin
    wait for 1 ns;
    r1 <= rotate_right(v, 1);
    r3 <= rotate_right(v, 3);
    u1 <= rotate_right(unsigned(v), 1);   -- no declared overload takes unsigned: numeric_bit's
    wait;
  end process;
end architecture;
