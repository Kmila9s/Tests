-- C11: initial values and bounds computed by user functions (Kmila gave 0 or 8 bits in silence).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity c11 is
end entity;

architecture rtl of c11 is
  type rec_t is record
    a : integer;
    b : std_logic;
  end record;
  function mkrec(x : integer) return rec_t is
  begin
    return (a => x, b => '1');
  end function;
  function twice(x : integer := 3) return integer is
  begin
    return x * 2;
  end function;
  constant K : integer := 4;
  function eight return integer is
  begin
    return K * 2;
  end function;
  function log2c(x : natural) return natural is
    variable v, n : natural := 0;
  begin
    v := 1;
    while v < x loop
      v := v * 2;
      n := n + 1;
    end loop;
    return n;
  end function;
  constant R  : rec_t := mkrec(7);
  constant RA : rec_t := (a => 5, b => '0');
  signal from_record_call : integer := R.a;
  signal from_record_bit  : std_logic := R.b;
  signal from_field       : integer := RA.a;
  signal from_default_arg : integer := twice;
  signal from_no_params   : integer := eight;
  signal sized_by_call    : unsigned(log2c(16) - 1 downto 0) := (others => '1');
begin
end architecture;
